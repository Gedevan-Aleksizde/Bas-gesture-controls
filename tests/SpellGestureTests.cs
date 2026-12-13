using System;
using System.IO;
using System.Linq;
using ImmersiveGestures;

internal static partial class GestureTests
{
    private static void SpellTests()
    {
        Test("A forwarded native trigger stays native until release even when caster firing drops", () =>
        {
            var input = new SpellCastInput();
            Check(input.RouteNative(.8f, false, false, false) == .8f, "Initial native press was consumed");
            // Cast can keep castPressed while Fire rejects grip or changes state.
            // A later hand pose must not reinterpret that same physical press.
            Check(input.RouteNative(.8f, true, false, false) == .8f && !input.Reserved,
                "A sign turned an already forwarded native press into release");
            input.Reserve();
            Check(input.Axis(false) == .8f && !input.Reserved, "Frame-side reservation stole an ongoing native press");
            Check(input.RouteNative(0, true, false, false) == 0, "Native release was blocked");
            Check(input.RouteNative(1, true, false, false) == 0 && input.Reserved, "A fresh sign cannot reserve after native release");
        });
        Test("An existing native charge survives entering any sign context", () =>
        {
            var input = new SpellCastInput();
            Check(input.RouteNative(.8f, false, false, true) == .8f, "Native charging axis changed");
            for (int i = 0; i < 90; i++)
                Check(input.RouteNative(.8f, true, false, true) == .8f && !input.Reserved, "Entering a sign cancels an existing charge");
            Check(input.RouteNative(0, true, false, true) == 0, "Physical release was swallowed");
            Check(input.RouteNative(1, true, false, false) == 0 && input.Reserved, "Fresh sign input no longer reserves the trigger after release");
        });
        Test("Independent native input outside the sign pose survives sign release", () =>
        {
            var input = new SpellCastInput();
            Check(input.RouteNative(0, true, true, true) == 1, "Owned sign did not charge");
            Check(input.RouteNative(.7f, false, true, true) == 1 && input.NativePressActive && !input.Reserved,
                "A separate physical press during sign charging was consumed");
            Check(input.Axis(false) == .7f, "Ending the sign cancelled the independent trigger");
            Check(input.RouteNative(.7f, true, false, false) == .7f, "Next sign frame cancelled native continuation");
            Check(input.RouteNative(0, true, false, false) == 0 && !input.NativePressActive, "Release left native ownership latched");
        });
        Test("Native press ownership remains per hand and resets on unavailable input", () =>
        {
            var left = new SpellCastInput(); var right = new SpellCastInput();
            left.RouteNative(.6f, false, false);
            Check(left.NativePressActive && right.RouteNative(1, true, false) == 0 && right.Reserved,
                "Native ownership leaked across hands");
            left.RouteNative(.6f, true, false, true);
            Check(left.RouteNative(.4f, true, false, false) == .4f, "Caster flag loss stole a held input");
            foreach (float value in new[] { float.NaN, float.PositiveInfinity, -1f })
            {
                left.Observe(value);
                Check(!left.NativePressActive && !left.Reserved && left.Axis(false) == 0, "Invalid input retained native ownership");
                left.RouteNative(.6f, false, false);
            }
        });
        Test("Existing native charging clears stale trigger reservations without releasing either hand", () =>
        {
            var left = new SpellCastInput(); var right = new SpellCastInput();
            left.RouteNative(1, true, false);
            Check(left.Reserved, "Test did not enter reserved sign input");
            Check(left.RouteNative(.6f, true, false, true) == .6f && !left.Reserved, "A stale reservation cancels externally started charging");
            Check(right.RouteNative(1, true, false, false) == 0 && right.Reserved, "Other hand inherits the charging hand's lock");
            Check(left.RouteNative(.6f, true, false, true) == .6f, "Other hand's sign interrupts native charging");
        });
        Test("Changed sign ends charge after a short grace and rearms selection", () =>
        {
            var sign = new HandSignGesture(); var h = Hand(0, -.2f, .5f); h.Palm = new V3(0, 0, 1); h.Index = 1;
            sign.Step(h, true, .2f); Check(sign.Step(h, true, .15f) == 8, "Sign not acquired at 350ms");
            h.Index = 0; Check(sign.ContinueCharge(h, true, .07f), "Grace too short"); Check(!sign.ContinueCharge(h, true, .02f), "Changed sign charge persists");
            Check(sign.Step(h, true, .2f) == -1, "New sign selected immediately"); Check(sign.Step(h, true, .15f) == 0, "New sign fails fresh hold");
        });
        Test("Original sign restoration resets the short release grace", () =>
        {
            var sign = new HandSignGesture(); var h = Hand(0, -.2f, .5f); h.Palm = new V3(0, 0, 1); sign.Step(h, true, .2f); sign.Step(h, true, .15f);
            h.Index = 1; Check(sign.ContinueCharge(h, true, .05f), "Short transition stopped charge"); h.Index = 0; Check(sign.ContinueCharge(h, true, .05f), "Original sign did not restore"); h.Index = 1; Check(sign.ContinueCharge(h, true, .05f), "Grace not reset"); Check(!sign.ContinueCharge(h, true, .04f), "Changed shape did not release");
        });
        ShapeTests();
        Test("Untracked grip/trigger pointing works with the game's relaxed curl baseline", () =>
        {
            foreach (float baseline in new[] { 0f, .2f, .4f, .5f, .7f })
            {
                var h = Hand(); h.Index = baseline; h.Middle = h.Ring = h.Little = 1; h.Thumb = 1;
                Check(PatternTrace.IsPointing(h, false, baseline), "Grip-only pointing rejected at baseline " + baseline);
                h.Index = 1; Check(!PatternTrace.IsPointing(h, false, baseline), "Pressed trigger remained pointing");
                h.Index = h.Middle = h.Ring = h.Little = baseline;
                Check(!PatternTrace.IsPointing(h, false, baseline), "Released grip started tracing");
            }
        });
        Test("Tracked pattern pointing retains its existing absolute finger thresholds", () =>
        {
            var h = Hand(); h.Index = .3f; h.Middle = h.Ring = h.Little = .6f;
            Check(PatternTrace.IsPointing(h, true, .5f), "Tracked input incorrectly normalized");
            h.Index = .4f; h.Middle = h.Ring = h.Little = 1;
            Check(!PatternTrace.IsPointing(h, true, .5f), "Tracked relaxed index accepted");
        });
        Test("Untracked pattern pose rejects invalid inputs and occupied hands", () =>
        {
            var h = Hand(); h.Index = .5f; h.Middle = h.Ring = h.Little = 1;
            h.Available = false; Check(!PatternTrace.IsPointing(h, false, .5f), "Busy hand traced");
            h.Available = true;
            foreach (float invalid in new[] { -1f, 1f, float.NaN, float.PositiveInfinity })
                Check(!PatternTrace.IsPointing(h, false, invalid), "Invalid baseline accepted");
            foreach (float invalid in new[] { -1f, 2f, float.NaN, float.PositiveInfinity })
            { h.Middle = invalid; Check(!PatternTrace.IsPointing(h, false, .5f), "Invalid curl accepted"); }
        });
        Test("Untracked drawing commits the intended magic pattern when grip is released", () =>
        {
            var h = Hand(); h.Index = .5f; h.Middle = h.Ring = h.Little = 1;
            var trace = new PatternTrace(); var bindings = new SpellBindings();
            foreach (char node in SpellBindings.DefaultExamplePattern)
                Check(trace.Step(PatternTrace.Node(node - '0'), PatternTrace.IsPointing(h, false, .5f), .1f) == null, "Trace committed before grip release");
            h.Middle = h.Ring = h.Little = .5f;
            bool pointing = PatternTrace.IsPointing(h, false, .5f);
            Check(trace.Step(default, pointing, .1f) == null, "Brief release committed early");
            string pattern = trace.Step(default, pointing, .03f);
            Check(bindings.Match(pattern, -1, new[] { "Fire" }) == "Fire", "Untracked Fire trace did not match");
            Check(!trace.Active, "Released controller retained trace");
        });
        Test("Fire sign reserves the shared index trigger before confirmation and releases its charge", () =>
        {
            var input = new SpellCastInput(); var sign = new HandSignGesture();
            var hand = Hand(0, -.2f, .5f); hand.Palm = new V3(0, 0, 1);
            // The trigger can rise before index curl reaches the sign threshold.
            hand.Index = .2f;
            Check(input.RouteNative(.1f, HandSignGesture.CanRecognize(hand, true), false) == 0,
                "Index trigger starts an old spell before the Fire sign can confirm");
            hand.Index = .9f;
            Check(input.RouteNative(1, true, false) == 0, "Trigger blocks recognition during the half-second hold");
            sign.Step(hand, true, .125f); sign.Step(hand, true, .125f);
            Check(sign.Step(hand, true, .1f) == 8, "Fire sign does not confirm");
            Check(new SpellBindings().Match(null, sign.HeldSign, new[] { "Fire" }) == "Fire", "Sign 4 does not select Fire");
            Check(input.Axis(true) == 1, "Confirmed Fire sign cannot charge");
            sign.Reset();
            Check(input.Axis(false) == 0, "Shared trigger keeps Fire charging after its sign ends");
            Check(input.RouteNative(1, false, false) == 0, "Leaving the pose leaks a consumed trigger press");
            input.RouteNative(0, false, false);
            Check(input.RouteNative(.8f, false, false) == .8f, "Normal trigger does not recover for the next physical press");
        });
        Test("Trigger reservation is per hand and ordinary casting survives outside sign recognition", () =>
        {
            var left = new SpellCastInput(); var right = new SpellCastInput();
            Check(left.RouteNative(1, true, false) == 0 && right.RouteNative(.7f, false, false) == .7f,
                "A left-hand sign consumes the other hand's trigger");
            Check(left.RouteNative(0, true, true) == 1, "Physical release interrupts a confirmed sign's charge");
            Check(!left.Reserved && left.Axis(false) == 0, "Released shared input remains latched");
            Check(left.RouteNative(.4f, false, false) == .4f, "Disabled or out-of-pose signs block a normal cast");
            Check(right.Axis(false) == .7f, "Other hand's manual cast was lost");
        });
        Test("Drawing the displayed default patterns as straight segments selects every spell", () =>
        {
            foreach (string id in new[] { "Fire", "Lightning", "Gravity", SpellBindings.SlowTime })
            {
                var store = new SpellBindings(); var trace = new PatternTrace();
                foreach (char node in SpellBindings.Default(id).Pattern) trace.Step(PatternTrace.Node(node - '0'), true, .1f);
                string actual = trace.Step(default, false, .13f);
                Check(store.Match(actual, -1, new[] { id }) == id, id + " default stroke produced " + actual + " and failed to match");
            }
        });
        Test("Straight-stroke matching keeps explicit traces and rejects equivalent conflicting bindings", () =>
        {
            var store = new SpellBindings(); store.Get("Custom").Pattern = "13";
            Check(store.Match("123", -1, new[] { "Custom" }) == "Custom", "Crossed middle node rejects a displayed straight arrow");
            Check(store.Match("13", -1, new[] { "Custom" }) == "Custom", "A curved trace matching the explicit nodes was lost");
            Check(!store.Assign(new SpellBinding { SpellId = "Other", Pattern = "123" }, new[] { "Custom", "Other" }), "Equivalent straight strokes can be assigned to two spells");
            store.Get("Other").Pattern = "123";
            Check(store.Match("123", -1, new[] { "Custom", "Other" }) == null, "Loaded straight-stroke conflicts choose an arbitrary spell");
            Check(store.Match("12", -1, new[] { "Custom" }) == null, "Incomplete stroke selects a spell");
        });
        Test("Unified TK editor migrates normal input independently and never overwrites saved choices", () =>
        {
            var store = new SpellBindings();
            store.Get("$TKSpin").NormalInputConfigured = true;
            store.Get("$TKSpin").BlockNormalInput = false;
            store.ImportTelekinesisNormalInputs(i => i < 3 ? (int?)1 : null);
            Check(store.Get("$TKGrab").BlockNormalInput && !store.Get("$TKSpin").BlockNormalInput
                && store.Get("$TKPull").BlockNormalInput && !store.Get("$TKRepel").BlockNormalInput, "Legacy normal-input settings were merged or lost");
            store.ImportTelekinesisNormalInputs(i => 0);
            Check(store.Get("$TKGrab").BlockNormalInput, "Legacy store overwrote dedicated editor setting");
            var draft = store.Get("$TKGrab").Copy(); draft.BlockNormalInput = false;
            Check(store.Get("$TKGrab").BlockNormalInput, "Draft edits apply before save");
            Check(store.Assign(draft, SpellBindings.TelekinesisIds) && !store.Get("$TKGrab").BlockNormalInput, "Saving a normal-input edit does not update the binding");
        });
        Test("A confirmed sign stays held for charging without repeatedly selecting the spell", () =>
        {
            var sign = new HandSignGesture(); var hand = Hand(0, -.2f, .5f);
            hand.Palm = new V3(0, 0, 1); hand.Index = .9f;
            Check(sign.HeldSign == -1, "Unconfirmed sign starts charging");
            sign.Step(hand, true, .125f); sign.Step(hand, true, .125f);
            Check(sign.HeldSign == -1 && sign.Step(hand, true, .1f) == 8 && sign.HeldSign == 8, "Confirmation does not start held state");
            for (int i = 0; i < 60; i++) Check(sign.Step(hand, true, .01f) == -1 && sign.HeldSign == 8, "Held charge reselects or loses its spell");
            hand.Index = 0; hand.Middle = .9f;
            sign.Step(hand, true, .1f);
            Check(sign.HeldSign == -1, "Changing shape keeps previous spell charging");
            sign.Step(hand, true, .125f);
            Check(sign.Step(hand, true, .125f) == 4 && sign.HeldSign == 4, "New sign does not confirm independently");
            hand.Palm = new V3(0, -1, 0); sign.Step(hand, true, .01f);
            Check(sign.HeldSign == -1, "Dropping the pose keeps charging");
        });
        Test("Charge continuation survives hand movement and facing changes until sign cancellation", () =>
        {
            var sign = new HandSignGesture(); var hand = Hand(0, -.2f, .5f); hand.Palm = new V3(0, 0, 1);
            sign.Step(hand, true, .125f); sign.Step(hand, true, .125f); sign.Step(hand, true, .1f);
            Check(sign.HeldSign == 0, "All-open Gravity cannot charge");
            foreach (var direction in new[] { new V3(0, -1, 0), new V3(0, 0, -1), new V3(1, 0, 0) })
            {
                hand.Palm = direction; hand.ArmDirection = direction;
                Check(!HandSignGesture.CanRecognize(hand, true), "Initial recognition must still require the presentation pose");
                Check(sign.ContinueCharge(hand, true, .5f) && sign.HeldSign == 0, "Moving or rotating the hand, including a slow frame, cancelled an unchanged sign");
            }
            Check(sign.ContinueCharge(hand, true, 0), "A paused frame cancelled the charge");
            hand.Index = .5f; sign.ContinueCharge(hand, true, .05f);
            Check(sign.HeldSign == 0, "Brief finger noise interrupts charging");
            sign.ContinueCharge(hand, true, .08f);
            Check(sign.HeldSign == -1, "Intermediate finger values did not end charging");
            hand.Palm = new V3(0, -1, 0);
            Check(!sign.ContinueCharge(hand, true, .1f) && sign.HeldSign == -1, "Cancelled sign restarted its charge");
            hand.Palm = new V3(0, 0, 1);
            hand.ArmDirection = new V3(0, 0, 1);
            hand.Index = 0; sign.Step(hand, true, .125f); sign.Step(hand, true, .125f); sign.Step(hand, true, .1f);
            sign.Reset(); Check(sign.HeldSign == -1, "Reset keeps charging");
        });
        Test("Native trigger and sign charging never release each other", () =>
        {
            var input = new SpellCastInput();
            Check(input.Axis(false) == 0 && input.Axis(true) == 1, "Sign did not send a full native cast input");
            input.Observe(.65f);
            Check(input.Axis(true) == 1 && input.Axis(false) == .65f, "Releasing sign cancels physical trigger");
            input.Observe(0);
            Check(input.Axis(true) == 1 && input.Axis(false) == 0, "Releasing physical trigger cancels sign or leaves stale charge");
            foreach (float invalid in new[] { float.NaN, float.PositiveInfinity, -1f, 2f })
            { input.Observe(invalid); Check(input.Axis(false) == 0, "Invalid input leaves a cast held"); }
        });
        Test("Spell trail acceptance follows the live trace region, pose and release grace", () =>
        {
            var trace = new PatternTrace();
            trace.Step(PatternTrace.Node(1), true, .01f);
            Check(trace.Active && trace.Accepting, "Valid tracing does not show acceptance");
            trace.Step(new V3(0, 0, .13f), true, .01f);
            Check(trace.Active && !trace.Accepting, "Out-of-plane hand still displays acceptance");
            trace.Step(PatternTrace.Node(2), true, .01f);
            Check(trace.Accepting, "Returning to the plane does not restore feedback");
            trace.Step(default, false, .05f);
            Check(trace.Active && !trace.Accepting, "Release grace keeps the trail visible after input stops");
            trace.Step(default, false, .08f);
            Check(!trace.Active && !trace.Accepting, "Completed tracing keeps its trail");
            trace.Step(PatternTrace.Node(1), true, .01f); trace.Reset();
            Check(!trace.Active && !trace.Accepting, "Reset keeps stale acceptance");
        });
        Test("Expired and overflowed traces never advertise input acceptance", () =>
        {
            var trace = new PatternTrace();
            for (int i = 0; i < 62; i++) trace.Step(PatternTrace.Node(1), true, .1f);
            Check(trace.Active && !trace.Accepting, "Six-second timeout still displays acceptance");
            trace.Reset();
            for (int i = 0; i < 10; i++) trace.Step(PatternTrace.Node(i % 2 == 0 ? 1 : 2), true, .01f);
            Check(trace.Digits.Length == 9 && !trace.Accepting, "Overflow still displays acceptance");
            trace.Step(PatternTrace.Node(1), true, .3f);
            Check(!trace.Active && !trace.Accepting, "Loading frame leaves feedback active");
        });
        Test("A native selection rejection rearms the held sign for a full hold; success stays latched", () =>
        {
            var sign = new HandSignGesture(); var hand = Hand(0, -.2f, .5f);
            hand.Palm = new V3(0, 0, 1); hand.Index = .9f;
            Check(sign.Step(hand, true, .125f) == -1 && sign.Step(hand, true, .125f) == -1 && sign.Step(hand, true, .1f) == 8, "Initial sign failed");
            sign.ConfirmSelection(false);
            Check(sign.Step(hand, true, .125f) == -1 && sign.Step(hand, true, .125f) == -1, "Failed selection retries without a full hold");
            Check(sign.Step(hand, true, .1f) == 8, "Held sign stayed latched after native rejection");
            sign.ConfirmSelection(true);
            for (int i = 0; i < 20; i++) Check(sign.Step(hand, true, .1f) == -1, "Successful selection repeats while holding sign");
        });
        Test("Dedicated TK editor imports legacy values once and preserves explicit unassignments", () =>
        {
            var store = new SpellBindings();
            store.Get("$TKGrab").Sign = -1;
            int[] previous = { 1, 32, 0, 24 };
            store.ImportTelekinesis(i => previous[i]);
            Check(store.Get("$TKGrab").Sign == -1, "Saved unassignment overwritten by legacy option");
            Check(store.Get("$TKSpin").Sign == 31 && store.Get("$TKPull").Sign == -1 && store.Get("$TKRepel").Sign == 0 && store.Get("$TKRepel").ExtendedSign == 8, "Old choice indices not migrated");
            store.ImportTelekinesis(i => 1);
            Check(store.Get("$TKSpin").Sign == 31, "Old options overwrote editor assignment on restart");
            var defaults = new SpellBindings(); defaults.ImportTelekinesis(i => i == 0 ? (int?)99 : null);
            Check(SpellBindings.TelekinesisIds.Select(id => defaults.Get(id).Sign).SequenceEqual(new[] { 7, 0, 8, 0 }), "Invalid or missing legacy value changed defaults");
        });
        Test("TK editor rejects overlapping operations without conflicting with magic signs", () =>
        {
            var store = new SpellBindings(); store.ImportTelekinesis(i => null);
            var binding = store.Get("$TKSpin").Copy(); binding.Sign = 0;
            Check(store.Assign(binding, SpellBindings.TelekinesisIds), "Overlapping TK action rejected");
            binding.Sign = 8;
            Check(store.Assign(binding, SpellBindings.TelekinesisIds), "TK cannot share a sign with Fire in a different context");
            binding.Sign = -1;
            Check(store.Assign(binding, SpellBindings.TelekinesisIds) && store.Match(null, 22, SpellBindings.TelekinesisIds) == null, "Unassigned action still matches");
            binding.Sign = 31; binding.ExtendedSign=0;
            Check(store.Assign(binding, SpellBindings.TelekinesisIds) && store.Match(null, 31, SpellBindings.TelekinesisIds) == "$TKSpin", "Five-finger editing did not reach matcher");
        });
        Test("Default spell patterns and signs follow AI requirements", () =>
        {
            Check(SpellBindings.Default("Fire").Pattern == "7895153" && SpellBindings.Default("Fire").Sign == 8, "Fire default");
            Check(SpellBindings.Default("Lightning").Pattern == "1475369" && SpellBindings.Default("Lightning").Sign == 4, "Lightning default");
            Check(SpellBindings.Default("Thunderbolt").Pattern == "1475369", "Thunderbolt alias default");
            Check(SpellBindings.Default("Gravity").Pattern == "75952" && SpellBindings.Default("Gravity").Sign == 16, "Gravity default bends only finger five (thumb)");
            Check(SpellBindings.Default(SpellBindings.SlowTime).Pattern == "98729" && SpellBindings.Default(SpellBindings.SlowTime).Sign == 3, "Slow time default");
        });
        Test("Custom spells start unassigned and cannot match an empty trace", () =>
        {
            var store = new SpellBindings(); var b = store.Get("CustomSpell");
            Check(b.Pattern == "" && b.Sign == -1, "Custom spell got an invented binding");
            Check(store.Match("", -1, new[] { b.SpellId }) == null, "Empty trace selected unassigned spell");
        });
        Test("Unavailable spells cannot be selected or edited", () =>
        {
            var store = new SpellBindings();
            Check(store.Match(SpellBindings.DefaultExamplePattern, -1, new[] { "Gravity" }) == null, "Unowned Fire selected");
            Check(!store.Assign(SpellBindings.Default("Fire"), new[] { "Gravity" }), "Unowned spell edited");
        });
        Test("Exact matches reject incomplete patterns and ambiguous assignments", () =>
        {
            var store = new SpellBindings();
            string pattern = SpellBindings.Default("Fire").Pattern;
            Check(store.Match(pattern.Substring(0, pattern.Length - 1), -1, new[] { "Fire" }) == null, "Prefix selected Fire");
            Check(store.Match(pattern, -1, new[] { "Fire" }) == "Fire", "Complete Fire trace rejected");
            store.Get("Other").Pattern = pattern;
            Check(store.Match(pattern, -1, new[] { "Fire", "Other" }) == null, "Conflict chose an arbitrary spell");
        });
        Test("Assignments reject duplicates but support unassigned and all-open signs", () =>
        {
            var store = new SpellBindings(); string[] ids = { "Fire", "Gravity", "Other" };
            Check(!store.Assign(new SpellBinding { SpellId = "Other", Pattern = SpellBindings.DefaultExamplePattern }, ids), "Duplicate pattern accepted");
            Check(!store.Assign(new SpellBinding { SpellId = "Other", Sign = SpellBindings.Default("Gravity").Sign }, ids), "Duplicate sign accepted");
            Check(store.Assign(new SpellBinding { SpellId = "Gravity", Pattern = "", Sign = -1 }, ids), "Unassign failed");
            Check(!store.Assign(new SpellBinding { SpellId = "Other", Pattern = "1", Sign = 0 }, ids), "Single point has no recognizable shape");
            Check(store.Assign(new SpellBinding { SpellId = "Other", Pattern = "12", Sign = 0 }, ids), "Line pattern or open sign rejected");
        });
        Test("Pattern validation permits revisits and rejects invalid lengths and consecutive duplicates", () =>
        {
            Check(SpellBindings.ValidPattern("81238") && SpellBindings.ValidPattern("123456789"), "Valid pattern rejected");
            foreach (string bad in new[] { "0", "12a", "11", "1234567891" }) Check(!SpellBindings.ValidPattern(bad), "Invalid pattern accepted: " + bad);
        });
        Test("Nine-point positions use keypad orientation", () =>
        {
            Check(PatternTrace.Node(7).X < 0 && PatternTrace.Node(7).Y > 0, "7 is not top-left");
            Check(PatternTrace.Node(3).X > 0 && PatternTrace.Node(3).Y < 0, "3 is not bottom-right");
            Check(PatternTrace.Node(5).Length == 0, "5 is not center");
        });
        Test("Tracing commits only after pose release and preserves closing-node revisits", () =>
        {
            var trace = new PatternTrace();
            foreach (int n in new[] { 8, 1, 2, 3, 8 }) Check(trace.Step(PatternTrace.Node(n), true, .1f) == null, "Trace committed early");
            Check(trace.Digits == "81238", "Fire path nodes incorrect: " + trace.Digits);
            Check(trace.Step(default, false, .05f) == null, "Brief pose noise committed trace");
            Check(trace.Step(default, false, .08f) == "81238" && !trace.Active, "Pose release did not commit");
            Check(trace.Step(default, false, .1f) == null, "Repeated commit");
        });
        Test("Fast straight movement records intervening nodes in order", () =>
        {
            var trace = new PatternTrace(); trace.Step(PatternTrace.Node(1), true, .01f);
            trace.Step(PatternTrace.Node(3), true, .01f);
            Check(trace.Digits == "123", "Fast movement skipped node 2");
        });
        Test("Out-of-plane movement does not connect unrelated samples", () =>
        {
            var trace = new PatternTrace(); trace.Step(PatternTrace.Node(1), true, .1f);
            trace.Step(new V3(0, 0, .3f), true, .1f);
            trace.Step(PatternTrace.Node(3), true, .1f);
            Check(trace.Digits == "13", "Out-of-plane movement fabricated intervening nodes");
        });
        Test("Overflow and loading frames never select a truncated pattern", () =>
        {
            var trace = new PatternTrace(); trace.Step(PatternTrace.Node(1), true, .01f);
            foreach (int n in new[] { 2, 3, 4, 5, 6, 7, 8, 9, 1 }) trace.Append(n);
            Check(trace.Step(default, false, .13f) == "", "Overflow committed a nine-node prefix");
            trace.Step(PatternTrace.Node(1), true, .01f); trace.Step(default, true, .3f);
            Check(!trace.Active && trace.Digits == "", "Loading frame retained trace");
        });
        Test("Finger numbering is little-ring-middle-index-thumb", () =>
        {
            var h = Hand();
            Check(HandSignGesture.Read(h) == 0, "All-open is not zero");
            h.Index = .9f; Check(HandSignGesture.Read(h) == 8, "Index is not finger 4");
            h.Index = 0; h.Little = h.Ring = .9f;
            Check(HandSignGesture.Read(h) == 3 && SpellBindings.SignText(3) == "1 2", "Slow-time finger numbers");
            h.Middle = .5f; Check(HandSignGesture.Read(h) == -1, "Ambiguous finger accepted");
        });
        Test("Hand signs require tracked forward pose and fire once per stable sign", () =>
        {
            var sign = new HandSignGesture(); var h = Hand(0, -.2f, .5f); h.Palm = new V3(0, 0, 1); h.Index = .9f;
            Check(sign.Step(h, false, .1f) == -1, "Unsupported controller accepted");
            int count = 0;
            for (int i = 0; i < 100; i++) if (sign.Step(h, true, .01f) == 8) count++;
            Check(count == 1, "Sign did not trigger exactly once");
            h.Index = .5f; sign.Step(h, true, .02f); h.Index = .9f;
            for (int i = 0; i < 60; i++) Check(sign.Step(h, true, .01f) == -1, "Brief noise rearmed held sign");
            h.Palm = new V3(0, 1, 0); sign.Step(h, true, .01f); h.Palm = new V3(0, 0, 1);
            for (int i = 0; i < 60; i++) if (sign.Step(h, true, .01f) == 8) count++;
            Check(count == 2, "Pose release did not rearm");
        });
        Test("All-open Gravity and a changed sign can be selected", () =>
        {
            var sign = new HandSignGesture(); var h = Hand(0, -.2f, .5f); h.Palm = new V3(0, 0, 1);
            Check(sign.Step(h, true, .125f) == -1 && sign.Step(h, true, .125f) == -1 && sign.Step(h, true, .1f) == 0, "Gravity zero sign rejected");
            h.Middle = .9f;
            sign.Step(h, true, .125f); sign.Step(h, true, .125f);
            Check(sign.Step(h, true, .1f) == 4, "Changed sign failed to select Lightning");
        });
        Test("Saved unassignments survive reload and replacement preserves a backup", () =>
        {
            string directory = Path.Combine(Path.GetTempPath(), "GestureBindingsTest-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(directory, "bindings.xml");
            try
            {
                var store = new SpellBindings(); var fire = store.Get("Fire"); fire.Pattern = ""; fire.Sign = -1;
                store.ImportTelekinesis(i => null); store.Get("$TKSpin").Sign = 31; store.Get("$TKSpin").ExtendedSign=0; store.Get("$TKGrab").Sign = -1;
                store.ImportTelekinesisNormalInputs(i => i == 0 ? (int?)1 : 0);
                store.Save(path);
                var loaded = SpellBindings.Load(path);
                loaded.ImportTelekinesis(i => 1);
                loaded.ImportTelekinesisNormalInputs(i => 0);
                Check(loaded.Get("$TKGrab").BlockNormalInput && !loaded.Get("$TKSpin").BlockNormalInput, "Normal-input settings did not survive XML reload");
                Check(loaded.Get("$TKSpin").Sign == 31 && loaded.Get("$TKGrab").Sign == -1, "TK editor settings did not survive disk reload");
                Check(loaded.Get("Fire").Pattern == "" && loaded.Get("Fire").Sign == -1, "Defaults overwrote explicit unassignment");
                loaded.Get("Custom").Pattern = "147"; loaded.Save(path);
                Check(File.Exists(path + ".bak") && SpellBindings.Load(path).Get("Custom").Pattern == "147", "Atomic replacement or backup failed");
                File.WriteAllText(path, "<SpellBindings><Version>99</Version></SpellBindings>");
                bool rejected = false; try { SpellBindings.Load(path); } catch (InvalidDataException) { rejected = true; }
                Check(rejected, "Unknown settings version accepted");
            }
            finally
            {
                foreach (string file in new[] { path, path + ".bak", path + ".tmp" }) if (File.Exists(file)) File.Delete(file);
                if (Directory.Exists(directory)) Directory.Delete(directory);
            }
        });
    }
}
