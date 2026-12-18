using System;
using ImmersiveGestures;

internal static partial class GestureTests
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
        Position = new V3(x, y, z),
        Palm = new V3(0, 1, 0),
        IndexDirection = new V3(0, 1, 0),
        Available = true,
        ArmDirection = new V3(0, y + .25f, z).Normalized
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
    public static int Main()
    {
        try { GestureDefaults.Load(System.IO.Path.Combine(AppContext.BaseDirectory, "GestureDefaults.json")); GestureDefaultsTests(); Run(); return 0; }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    private static void Run()
    {
        Test("Window grips require a fresh press near either handle", () =>
        {
            var grab = new PanelGrab();
            Check(!grab.Pressed(0, true), "Opening grip picked up the window");
            grab.Pressed(0, false);
            Check(grab.Pressed(0, true) && !grab.Pressed(0, true), "Grip edge not isolated");
            foreach (var p in new[] { new V3(0, 0, 0), new V3(350, 401, 0), new V3(0, -401, -300) })
                grab.Begin(0, p, default, default);
            Check(grab.Owner == -1, "Grid, side or distant grip grabbed panel");
            foreach (int hand in new[] { 0, 1 })
            {
                int bar = hand == 0 ? 1 : -1;
                var grip = new V3(.1f, .2f, .3f);
                var panel = new V3(0, -.2f, .55f);
                grab.Begin(hand, new V3(10, bar * PanelGrab.BarY, -125), grip, panel);
                Check(grab.Owner == hand && grab.Bar == bar, "Wrong hand or handle");
                Check(!grab.Move(1 - hand, grip), "Other hand stole panel");
                var delta = new V3(.1f, -.08f, .15f);
                Check(grab.Move(hand, grip + delta) && (grab.Position - panel - delta).Length < .00001f, "Panel snapped or lost depth");
                grab.Reset();
                Check(!grab.Move(hand, grip) && !grab.Pressed(hand, true), "Release did not detach panel");
            }
            grab.Begin(0, new V3(0, 401, 0), default, default);
            Check(!grab.Move(0, new V3(5, 0, 0)) && grab.Owner < 0, "Tracking jump displaced panel");
        });
        IconTests(); FixedGridTests();
        LineFeedbackTests();
        TelekinesisTests();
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
            h.Palm.Z = .50f;
            Check(!Poses.Wheel(h, 1, false) && Poses.Wheel(h, 1, true), "Missing hysteresis");
        });
        Test("Held items and disabled mode cannot trigger wheels", () =>
        {
            var h = Hand(0, -.2f, .5f); h.Palm = new V3(0, 0, 1);
            Check(!Poses.Wheel(h, 0, false), "Disabled pose active");
            h.Available = false; Check(!Poses.Wheel(h, 1, false), "Occupied hand active");
        });
        Test("Palm-forward wheel accepts a relaxed diagonal hand at a natural reach", () =>
        {
            var h = Hand(-.25f, -.40f, .30f);
            h.Palm = new V3(.7f, .2f, .68f);
            h.Index = .4f; h.Middle = .42f; h.Ring = .36f; h.Little = .46f;
            Check(Poses.Wheel(h, 1, false), "Natural palm pose rejected by combined angle, reach and curl limits");
        });
        Test("Point-up wheel accepts a shoulder-height wrist and partly curled fingers", () =>
        {
            var h = Hand(.25f, -.35f, .30f);
            h.IndexDirection = new V3(.7f, .70f, .14f);
            h.Index = .4f; h.Middle = .48f; h.Ring = .7f; h.Little = .65f;
            Check(Poses.Wheel(h, 2, false), "Natural upward point required the wrist to be at eye height");
        });
        Test("Point-up requires index extended and other fingers curled", () =>
        {
            var h = Hand(0, .1f); h.Middle = h.Ring = h.Little = .8f;
            Check(Poses.Wheel(h, 2, false), "Point-up rejected");
            h.Index = .9f; Check(!Poses.Wheel(h, 2, false), "Fist accepted");
            h.Index = 0; h.IndexDirection = new V3(0, 0, 1);
            Check(!Poses.Wheel(h, 2, false), "Horizontal pointing accepted");
        });
        Test("Wheel acquisition tolerates drift after entering and still requires half a second", () =>
        {
            var wheel = new WheelGesture(); var h = Hand(0, -.3f, .35f); h.Palm = new V3(0, 0, 1);
            Check(!wheel.Step(h, 1, .1f), "Wheel opened immediately");
            h.Palm.Z = .50f; h.Index = h.Middle = h.Ring = h.Little = .58f;
            Check(!Poses.Wheel(h, 1, false), "Drift sample unexpectedly in entry region");
            for (int i = 0; i < 3; i++) Check(!wheel.Step(h, 1, .1f), "Wheel opened before half a second");
            Check(wheel.Step(h, 1, .11f), "Acquisition reset on drift within retention region");
            h.Index = .9f;
            Check(wheel.Step(h, 1, .10f), "Short tracking noise closed wheel");
            Check(!wheel.Step(h, 1, .11f) && wheel.Progress == 0, "Sustained release left wheel open");
        });
        Test("Wheel mode changes and occupied hands immediately cancel recognition", () =>
        {
            var wheel = new WheelGesture(); var h = Hand(0, -.3f, .35f); h.Palm = new V3(0, 0, 1);
            for (int i = 0; i < 6; i++) wheel.Step(h, 1, .1f);
            Check(wheel.Active, "Wheel did not arm");
            Check(!wheel.Step(h, 0, .01f), "Disabled mode retained wheel");
            for (int i = 0; i < 6; i++) wheel.Step(h, 1, .1f);
            h.Available = false;
            Check(!wheel.Step(h, 1, .01f), "Occupied hand retained wheel");
        });
        Test("Expanded wheel regions reject fists, lowered hands, backward palms and invalid curls", () =>
        {
            var h = Hand(0, -.3f, .35f); h.Palm = new V3(0, 0, -1);
            Check(!Poses.Wheel(h, 1, false), "Backward palm accepted");
            h.Palm.Z = 1; h.Index = .9f;
            Check(!Poses.Wheel(h, 1, false) && !Poses.Wheel(h, 2, false), "Fist accepted");
            h.Index = 0; h.ArmDirection = new V3(0, -1, 0);
            Check(!Poses.Wheel(h, 1, false) && !Poses.Wheel(h, 2, false), "Waist-level hand accepted");
            h.ArmDirection = new V3(0, 0, 1); h.Middle = float.NaN;
            Check(!Poses.Wheel(h, 1, false) && !Poses.Wheel(h, 2, false), "Invalid fingers accepted");
            h.Middle = h.Ring = h.Little = 0;
            Check(!Poses.Wheel(h, 2, false), "Open hand accepted as point-up");
            h.Index = h.Middle = h.Ring = h.Little = .46f;
            Check(!Poses.Wheel(h, 2, false) && !Poses.Wheel(h, 2, true), "Uniform relaxed curl masqueraded as an extended index");
        });
        Test("Palm wheel and signs accept the same direction at short and long reaches", () =>
        {
            foreach (float reach in new[] { .08f, .18f, .35f, .7f, 1.4f })
            {
                var h = Hand(.2f, -.3f, reach); h.Palm = new V3(0, 0, 1);
                h.ArmDirection = (new V3(.2f, -.1f, 1) * reach).Normalized;
                var wheel = new WheelGesture(); var sign = new HandSignGesture();
                int selected = -1;
                for (int i = 0; i < 6; i++)
                {
                    wheel.Step(h, 1, .1f);
                    int result = sign.Step(h, true, .1f);
                    if (result >= 0) selected = result;
                }
                Check(wheel.Active && selected == 0, "Reach-dependent recognition at " + reach);
            }
        });
        Test("Point-up wheel has no wrist position or arm reach requirement", () =>
        {
            foreach (var position in new[] { new V3(0, -.9f, .08f), new V3(1.5f, 1, -.4f) })
            {
                var h = Hand(); h.Position = position; h.ArmDirection = default;
                h.Middle = h.Ring = h.Little = .8f;
                var wheel = new WheelGesture();
                for (int i = 0; i < 6; i++) wheel.Step(h, 2, .1f);
                Check(wheel.Active, "Wrist position restricted upward pointing");
            }
        });
        Test("Palm wheel and signs reject non-forward or unavailable arm directions", () =>
        {
            foreach (var direction in new[] { default(V3), new V3(0, -1, 0), new V3(0, 0, -1) })
            {
                var h = Hand(); h.Palm = new V3(0, 0, 1); h.ArmDirection = direction;
                var sign = new HandSignGesture();
                Check(!Poses.Wheel(h, 1, false), "Non-forward arm opened wheel");
                for (int i = 0; i < 6; i++) Check(sign.Step(h, true, .1f) == -1, "Non-forward arm selected spell");
            }
            var drift = Hand(); drift.Palm = new V3(0, 0, 1); drift.ArmDirection = new V3(0, -.95f, .3f).Normalized;
            Check(!Poses.Wheel(drift, 1, false) && Poses.Wheel(drift, 1, true), "Arm direction lacks retention tolerance");
        });
        Test("Both wheel methods activate at common VR frame rates", () =>
        {
            foreach (int mode in new[] { 1, 2 }) foreach (int rate in new[] { 72, 90, 120, 144 })
                {
                    var wheel = new WheelGesture(); var h = Hand(0, -.35f, .35f); h.Palm = new V3(.6f, 0, .8f);
                    if (mode == 2) h.Middle = h.Ring = h.Little = .65f;
                    int frame = 0;
                    while (!wheel.Active && frame < rate) { wheel.Step(h, mode, 1f / rate); frame++; }
                    Check(wheel.Active && Math.Abs(frame / (float)rate - .5f) < .02f, "Wheel timing differs at " + rate);
                }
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
        Test("Facing palms prepare the book without crossing the hands", () =>
        {
            var b = new BookGesture(); Join(out var l, out var r);
            l.Position.X = -.11f; r.Position.X = .11f;
            b.Step(l, r, false, .20f);
            Check(!b.Preview, "Offset skipped the preparation hold");
            b.Step(l, r, false, .06f);
            Check(b.Preview && b.Guidance.Cue == BookCue.Ready, "Facing palms did not prepare");
            l.Position.X = -.18f; r.Position.X = .18f;
            l.Palm = r.Palm = new V3(0, 1, 0);
            Check(b.Step(l, r, false, .01f) == BookAction.Open, "Opening failed after palm preparation");
        });
        Test("Palm offset applies only to approaching palm surfaces", () =>
        {
            var b = new BookGesture(); Join(out var l, out var r);
            l.Position.X = -.13f; r.Position.X = .13f;
            Ready(b, l, r); Check(!b.Preview, "Distant palms triggered preparation");
            l.Position.X = .11f; r.Position.X = -.11f;
            Ready(b, l, r); Check(!b.Preview, "Outward palms received an offset");
            l.Position.X = -.2f; r.Position.X = .2f;
            b.Step(l, r, true, .01f); b.Step(l, r, true, .01f); b.Step(l, r, true, .01f);
            l.Position.X = -.11f; r.Position.X = .11f;
            Check(b.Step(l, r, true, .01f) == BookAction.None, "Closing distance changed");
            l.Position.X = -.07f; r.Position.X = .07f;
            Check(b.Step(l, r, true, .01f) == BookAction.Close, "Original closing distance stopped working");
        });
        Test("Book gesture away from chest is ignored", () =>
        {
            var b = new BookGesture(); Join(out var l, out var r); l.Position.Y = r.Position.Y = .2f;
            Ready(b, l, r); Check(!b.Preview, "Above-head book accepted");
        });
        Test("Brief finger noise during book opening preserves the preview", () =>
        {
            var b = new BookGesture(); Join(out var l, out var r); Ready(b, l, r);
            l.Index = .4f;
            b.Step(l, r, false, .01f);
            Check(b.Preview, "One noisy finger sample cancelled the prepared book");
            l.Index = 0;
            l.Position.X = -.2f; r.Position.X = .2f;
            l.Palm = r.Palm = new V3(0, 1, 0);
            Check(b.Step(l, r, false, .01f) == BookAction.Open, "Could not finish after a brief gap");
        });
        Test("Sustained loss of the book pose cancels the preview", () =>
        {
            var b = new BookGesture(); Join(out var l, out var r); Ready(b, l, r);
            l.Available = false;
            b.Step(l, r, false, .13f);
            Check(!b.Preview, "Unavailable hand retained preview");
        });
        Test("Book preview survives 100ms of noise but cancels after 120ms", () =>
        {
            var b = new BookGesture(); Join(out var l, out var r); Ready(b, l, r);
            l.Index = .4f;
            for (int i = 0; i < 10; i++) b.Step(l, r, false, .01f);
            Check(b.Preview, "Brief pose loss cancelled preview");
            for (int i = 0; i < 4; i++) b.Step(l, r, false, .01f);
            Check(!b.Preview, "Sustained pose loss retained preview");
        });
        Test("Book preview expires without opening", () =>
        {
            var b = new BookGesture(); Join(out var l, out var r); Ready(b, l, r);
            l.Position.X = -.1f; r.Position.X = .1f;
            for (int i = 0; i < 410; i++) b.Step(l, r, false, .01f);
            Check(!b.Preview, "Preview never expired");
            Ready(b, l, r);
            Check(!b.Preview, "Held palms restarted an expired preview");
            l.Position.X = -.16f; r.Position.X = .16f;
            b.Step(l, r, false, .01f);
            Join(out l, out r); Ready(b, l, r);
            Check(b.Preview, "Fresh join did not rearm the preview");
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
        Test("Book has no guidance clutter before the preparation wait completes", () =>
        {
            var b = new BookGesture(); Join(out var l, out var r);
            l.Position.X = -.15f; r.Position.X = .15f;
            b.Step(l, r, false, .01f);
            Check(!b.Preview && b.Guidance.Cue == BookCue.None, "Unrequested joining guidance shown");
        });
        Test("Book displays completion after a quarter second without waiting-progress guidance", () =>
        {
            var b = new BookGesture(); Join(out var l, out var r);
            b.Step(l, r, false, .2f);
            Check(!b.Preview && b.Guidance.Cue == BookCue.None, "Preparation finished before 0.25 seconds");
            b.Step(l, r, false, .06f);
            Check(b.Preview && b.Guidance.Cue == BookCue.Ready && b.Guidance.Progress == 1, "No completion cue after quarter second");
        });
        Test("Book completion cue clears on reset, occupied hands and menu transition", () =>
        {
            var b = new BookGesture(); Join(out var l, out var r); Ready(b, l, r);
            b.Reset(); Check(b.Guidance.Cue == BookCue.None, "Reset retained guide");
            l.Available = false; b.Step(l, r, false, .01f);
            Check(b.Guidance.Cue == BookCue.None, "Guide shown with occupied hand");
            l.Available = true; b.Step(l, r, true, .01f);
            Check(b.Guidance.Cue == BookCue.None, "Guide obscures the open menu");
        });
        Test("Open book shows inward closing guidance and its targets close the book", () =>
        {
            var b = new BookGesture(); Join(out var l, out var r);
            Ready(b, l, r);
            l.Position.X = -.2f; r.Position.X = .2f;
            l.Palm = r.Palm = new V3(0, 1, 0);
            Check(b.Step(l, r, false, .01f) == BookAction.Open, "Book did not open");
            b.Step(l, r, true, .01f); b.Step(l, r, true, .01f);
            Check(b.Guidance.Cue == BookCue.Close, "No closing cue after opening");
            Check(b.Guidance.LeftTarget.X > l.Position.X && b.Guidance.RightTarget.X < r.Position.X, "Closing arrows point outward");
            l.Position = b.Guidance.LeftTarget; r.Position = b.Guidance.RightTarget;
            l.Palm = new V3(1, 0, 0); r.Palm = new V3(-1, 0, 0);
            Check(b.Step(l, r, true, .01f) == BookAction.Close && b.Guidance.Cue == BookCue.None, "Closing target failed to close and hide cue");
        });
        Test("Opening and closing both exceed the book width", () =>
        {
            foreach (bool right in new[] { false, true }) foreach (bool shown in new[] { false, true })
                {
                    var swipe = new SwipeGesture(); var hand = Hand(0, 0); hand.Middle = hand.Ring = hand.Little = .8f;
                    swipe.Step(hand, shown, .01f, right);
                    float direction = (right ? 1 : -1) * (shown ? -1 : 1);
                    float threshold = .68f + .05f;
                    hand.Position.X = direction * (threshold - .001f);
                    Check(swipe.Step(hand, shown, .1f, right, bookWidth: .68f) == BookAction.None, "Short movement triggered swipe");
                    hand.Position.X = direction * threshold;
                    Check(swipe.Step(hand, shown, .1f, right, bookWidth: .68f) == (shown ? BookAction.Close : BookAction.Open), "Swipe boundary was rejected");
                }
        });
        Test("Left swipe opens and reverse closes without releasing the pose", () =>
        {
            var s = new SwipeGesture(); var h = Hand(.25f, 0); h.Middle = h.Ring = h.Little = .8f;
            s.Step(h, false, .1f); h.Position.X = -.4f;
            Check(s.Step(h, false, .1f) == BookAction.Open, "Swipe did not open");
            h.Position.X = .3f;
            Check(s.Step(h, true, .1f) == BookAction.None, "Swipe retriggered");
            Check(s.Step(h, true, .1f) == BookAction.None, "Swipe ignored cooldown");
            Check(s.Step(h, true, .1f) == BookAction.Close, "Reverse swipe did not close");
            Check(s.Step(h, false, .1f) == BookAction.None, "Stationary endpoint reopened menu");
        });
        Test("Right menu hand mirrors opening and closing directions", () =>
        {
            var s = new SwipeGesture(); var h = Hand(-.25f, 0); h.Middle = h.Ring = h.Little = .8f;
            s.Step(h, false, .1f, true); h.Position.X = .4f;
            Check(s.Step(h, false, .1f, true) == BookAction.Open, "Rightward opening rejected");
            h.Position.X = -.3f;
            Check(s.Step(h, true, .1f, true) == BookAction.None, "Right-hand cooldown ignored");
            s.Step(h, true, .1f, true);
            Check(s.Step(h, true, .1f, true) == BookAction.Close, "Leftward closing rejected");
        });
        Test("Right menu hand rejects the left-hand opening direction", () =>
        {
            var s = new SwipeGesture(); var h = Hand(.25f, 0); h.Middle = h.Ring = h.Little = .8f;
            s.Step(h, false, .01f, true); h.Position.X = -.1f;
            Check(s.Step(h, false, .1f, true) == BookAction.None, "Wrong direction opened menu");
        });
        Test("Changing menu hand discards the previous hand's movement", () =>
        {
            var s = new SwipeGesture(); var h = Hand(.2f, 0); h.Middle = h.Ring = h.Little = .8f;
            s.Step(h, false, .01f); h.Position.X = .6f;
            Check(s.Step(h, false, .1f, true) == BookAction.None, "Hand change fabricated a swipe");
            h.Position.X = .65f;
            Check(s.Step(h, false, .1f, true) == BookAction.None, "Old origin survived hand change");
            h.Position.X = 1.25f;
            Check(s.Step(h, false, .1f, true) == BookAction.Open, "New hand could not complete its own swipe");
        });
        Test("Recorded curved swipe is not erased at 32cm horizontal travel by its 18cm depth change", () =>
        {
            var s = new SwipeGesture(); var h = Hand(0, -.1f, .3f); h.Middle = h.Ring = h.Little = .8f;
            s.Step(h, true, .01f); int stroke = s.StrokeVersion;
            h.Position = new V3(.28f, -.09f, .47f); Check(s.Step(h, true, .1f) == BookAction.None, "Short arc closed early");
            h.Position = new V3(.32f, -.09f, .485f); s.Step(h, true, .1f);
            Check(s.PoseActive && s.StrokeVersion == stroke, "Recorded arc reset just before reaching the closing threshold");
            h.Position = new V3(.61f, -.11f, .5f);
            Check(s.Step(h, true, .1f) == BookAction.Close, "Curved 61cm horizontal swipe failed to close");
            s.Reset(); h.Position = new V3(0, -.1f, .3f); s.Step(h, true, .01f);
            h.Position.Z = .7f;
            Check(s.Step(h, true, .1f) == BookAction.None && s.PoseActive && !s.HasHorizontalMotion, "Forward-only motion triggered or reset the horizontal gesture");
            Check(Math.Abs(s.LineEnd.Z - s.LineStart.Z) < .0001f, "Forward-only movement extended the swipe line in depth");
        });
        Test("Recorded swipe height jitter and a brief pointing gap preserve the stroke", () =>
        {
            var s = new SwipeGesture(); var h = Hand(0, -.229f); h.Middle = h.Ring = h.Little = .8f;
            s.Step(h, true, .01f); int stroke = s.StrokeVersion;
            h.Position.Y = -.234f;
            s.Step(h, true, .02f);
            Check(s.PoseActive && s.StrokeVersion == stroke, "Five millimetres at the height boundary erased the line");
            h.Index = 1; s.Step(h, true, .02f);
            Check(s.PoseActive, "One tracking frame of a changed finger pose erased the line");
            h.Index = 0; h.Position.X = .60f;
            Check(s.Step(h, true, .02f) == BookAction.Close, "Preserved stroke failed its 60cm closing gesture");
        });
        Test("Stationary swipe preparation does not consume the movement time budget", () =>
        {
            var s = new SwipeGesture(); var h = Hand(.2f, 0); h.Middle = h.Ring = h.Little = .8f;
            s.Step(h, false, .1f); int stroke = s.StrokeVersion;
            for (int i = 0; i < 25; i++) s.Step(h, false, .1f);
            Check(s.PoseActive && s.StrokeVersion == stroke, "Idle pointing repeatedly reset the stroke and line");
            h.Position.X = -.45f;
            Check(s.Step(h, false, .1f) == BookAction.Open, "A prepared swipe could not open after waiting");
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
        Test("A single crossed node yields to the opening swipe outside the grid on either hand", () =>
        {
            foreach (bool right in new[] { false, true })
            {
                var swipe = new SwipeGesture();
                var spell = new FixedGridTrace(true);
                var arbitration = new SpellBookArbitration();
                var hand = Hand(0, 0); hand.Middle = hand.Ring = hand.Little = .8f;
                BookAction Move(float distance)
                {
                    hand.Position.X = right ? distance : -distance;
                    var action = swipe.Step(hand, false, .1f, right);
                    var filtered = arbitration.Filter(action, !spell.AwaitingRelease, right);
                    if (spell.AwaitingRelease) return filtered;
                    spell.Step(new V3(hand.Position.X, 0, 0), true, .1f);
                    return spell.AwaitingRelease ? arbitration.Complete(right, false) : filtered;
                }
                Move(0); Move(.125f); Move(.14f);
                Check(spell.Accepting && !swipe.ShowTrail(spell), "Blue line overlapped the spell line");
                Move(.22f);
                Check(spell.AwaitingRelease && !spell.GuideReady && swipe.ShowTrail(spell), "Swipe retained spell guide");
                Check(Move(.65f) == BookAction.Open && swipe.ShowTrail(spell), "Cancelled spell delayed opening");
                Check(arbitration.Complete(right, false) == BookAction.None, "Book opened twice");
                swipe.Reset(); spell.Reset();
                Move(0); Move(.125f);
                Check(Move(.65f) == BookAction.Open && spell.AwaitingRelease, "Fast exit left book pending");
                Check(arbitration.Complete(right, false) == BookAction.None, "Fast swipe opened twice");
            }
        });
        Test("Brief overshoot preserves a spell segment but a wide swipe cancels it", () =>
        {
            var s = new SwipeGesture(); var spell = new FixedGridTrace(true);
            var h = Hand(0, 0); h.Middle = h.Ring = h.Little = .8f;
            s.Step(h, false, .2f); h.Position.X = -.24f; s.Step(h, false, .1f);
            spell.Step(default, true, .01f);
            Check(s.ShowTrail(spell), "Idle grid suppressed swipe");
            spell.Step(FixedGridTrace.Node(4), true, .05f);
            spell.Step(FixedGridTrace.Node(5), true, .05f);
            spell.Step(new V3(.18f, 0, 0), true, .05f);
            Check(spell.PointCount >= 2 && !spell.Accepting && !s.ShowTrail(spell), "Swipe returned mid spell");
            spell.Step(new V3(.25f, 0, 0), true, .05f);
            Check(!spell.Active && spell.PointCount == 0 && spell.Points.Count == 0 && s.ShowTrail(spell), "Stale spell blocked swipe");
            spell.Step(default, true, .05f);
            Check(!spell.GuideReady && spell.Step(default, false, .15f) == null, "Cancelled spell restarted or matched");
            spell.Step(default, true, .05f);
            Check(spell.GuideReady, "Fresh gesture failed after release");
        });
        Test("Vertical drift cancels opening and closing until pointing is released", () =>
        {
            foreach (bool right in new[] { true, false })
            foreach (bool shown in new[] { true, false })
            foreach (float direction in new[] { -1f, 1f })
            {
                var s = new SwipeGesture(); var h = Hand(0, 0); h.Middle = h.Ring = h.Little = .8f;
                float travel = shown != right ? .7f : -.7f;
                s.Step(h, shown, .2f, right);
                h.Position.X = .1f; h.Position.Y = direction * .05f;
                s.Step(h, shown, .02f, right);
                Check(s.TrailReady && s.LineStart.Y == s.LineEnd.Y, "Line tilted with hand");
                h.Position.Y = direction * .061f;
                s.Step(h, shown, .02f, right);
                Check(s.VerticalCancelled && !s.TrailReady, "Excess height retained swipe");
                h.Position.Y = 0;
                s.Step(h, shown, .2f, right); h.Position.X += travel;
                Check(s.Step(h, shown, .1f, right) == BookAction.None && !s.PoseActive, "Cancelled swipe restarted");
                h.Index = 1; s.Step(h, shown, .01f, right); h.Index = 0; s.Step(h, shown, .2f, right);
                h.Position.X += travel;
                Check(s.Step(h, shown, .1f, right) == (shown ? BookAction.Close : BookAction.Open), "Fresh swipe rejected");
            }
        });
        Test("Swipe trail waits for a continuous 0.2-second pointing pose", () =>
        {
            var s = new SwipeGesture(); var h = Hand(.25f, 0); h.Middle = h.Ring = h.Little = .8f;
            s.Step(h, false, .19f);
            Check(s.PoseActive && !s.TrailReady, "Trail appeared before the delay");
            s.Step(h, false, .02f); Check(s.TrailReady, "Trail missing after delay");
            h.Available = false; s.Step(h, false, .01f);
            Check(!s.TrailReady, "Trail survived release");
            h.Available = true; s.Step(h, false, .19f);
            Check(!s.TrailReady, "Pose reentry skipped delay");
            s.Step(h, false, .02f); Check(s.TrailReady, "Reentered pose never displayed trail");
            s.Reset(); Check(!s.TrailReady, "Reset retained trail readiness");
        });
        Test("Opening waits for trail readiness and preserves the completed stroke for its trigger frame", () =>
        {
            var s = new SwipeGesture(); var h = Hand(.25f, 0); h.Middle = h.Ring = h.Little = .8f;
            s.Step(h, false, .01f); h.Position.X = -.4f;
            int stroke = s.StrokeVersion;
            Check(s.Step(h, false, .1f) == BookAction.None && !s.TrailReady, "Opening happened before its line could appear");
            Check(s.Step(h, false, .1f) == BookAction.Open && s.TrailReady, "Visible completed swipe failed to open");
            Check(s.StrokeVersion == stroke, "Trigger frame erased the completed swipe line");
            s.Step(h, true, .1f);
            Check(s.StrokeVersion == stroke + 1 && s.TrailReady, "Reverse stroke did not start on the next frame");
        });
        Test("Fast closing preserves a visible completed stroke even before the opening display delay", () =>
        {
            var s = new SwipeGesture(); var h = Hand(-.2f, 0); h.Middle = h.Ring = h.Little = .8f;
            s.Step(h, true, .01f); int stroke = s.StrokeVersion;
            h.Position.X = .45f;
            Check(s.Step(h, true, .1f) == BookAction.Close, "Fast closing was delayed");
            Check(s.TrailReady && s.CompletedStroke && s.StrokeVersion == stroke, "Closing hid or cleared its completion-frame line");
        });
        Test("Trail delay restarts on hand change, external menu changes and invalid movement", () =>
        {
            var s = new SwipeGesture(); var h = Hand(.25f, 0); h.Middle = h.Ring = h.Little = .8f;
            s.Step(h, false, .2f); Check(s.TrailReady, "Missing initial trail");
            s.Step(h, false, .01f, true); Check(!s.TrailReady, "New hand inherited display readiness");
            s.Step(h, false, .2f, true); Check(s.TrailReady, "New hand failed to arm trail");
            s.Step(h, true, .01f, true); Check(s.TrailReady, "Closing feedback waits after the menu appears");
            s.Step(h, true, .2f, true); h.Position.Y = .15f;
            s.Step(h, true, .01f, true); Check(!s.TrailReady, "Invalid vertical movement retained trail");
        });
        Test("Closing feedback is immediate after pose entry and after changing hands", () =>
        {
            foreach (int rate in new[] { 72, 90, 120, 144 })
            {
                var swipe = new SwipeGesture(); var hand = Hand(.1f, 0); hand.Middle = hand.Ring = hand.Little = .8f;
                swipe.Step(hand, true, 1f / rate); Check(swipe.TrailReady, "Closing feedback was delayed");
                swipe.Step(hand, true, 1f / rate, true); Check(swipe.TrailReady, "Changing closing hand restarted the wait");
                hand.Available = false; swipe.Step(hand, true, 1f / rate); Check(!swipe.TrailReady, "Unavailable hand displayed closing feedback");
                hand.Available = true; swipe.Step(hand, false, 1f / rate); Check(!swipe.TrailReady, "Opening wait was removed");
            }
        });
        Test("Swipe trail delay agrees across common VR frame rates", () =>
        {
            foreach (int rate in new[] { 72, 90, 120, 144 })
            {
                var s = new SwipeGesture(); var h = Hand(.25f, 0); h.Middle = h.Ring = h.Little = .8f;
                int frames = 0;
                while (!s.TrailReady && frames < rate) { s.Step(h, false, 1f / rate); frames++; }
                Check(s.TrailReady && Math.Abs(frames / (float)rate - .2f) < .02f, "Display delay differs at " + rate);
            }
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
        Test("Native release wins over a resting gesture", () =>
        {
            var c = new CombinedClick(); c.Step(true, false, true, false, out var down, out _);
            Check(down, "Native click ignored");
            c.Step(false, true, true, true, out down, out var up);
            Check(!down && up, "Native release was swallowed by thumb hold");
            c.Step(false, false, true, false, out down, out up); Check(!down && !up, "Thumb release duplicated native release");
        });
        Test("Held thumb cannot swallow repeated native UI clicks", () =>
        {
            var c = new CombinedClick();
            c.Step(false, false, true, true, out var down, out var up);
            Check(down && !up, "Initial gesture click missing");
            for (int i = 0; i < 4; i++)
            {
                c.Step(true, false, true, true, out down, out up);
                Check(down && !up, "Held thumb swallowed native trigger-down");
                c.Step(false, true, true, true, out down, out up);
                Check(!down && up, "Held thumb swallowed native trigger-up");
                c.Step(false, false, true, true, out down, out up);
                Check(!down && !up, "Resting thumb fabricated another click");
            }
            c.Step(false, false, true, false, out down, out up);
            Check(!down && !up, "Thumb release after native ownership duplicated release");
            c.Step(false, false, true, true, out down, out up);
            Check(down && !up, "Gesture could not rearm after thumb release");
            Check(c.Reset(), "Reset failed to release a held gesture");
        });
        Test("Native click down and up in the same sample survive", () =>
        {
            var c = new CombinedClick();
            c.Step(true, true, true, true, out var down, out var up);
            Check(down && up, "Short native UI click was dropped");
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
        SpellTests();
        Console.WriteLine(passed + " recognition tests passed.");
    }
}
