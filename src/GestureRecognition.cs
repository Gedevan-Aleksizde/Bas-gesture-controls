using System;

namespace ImmersiveGestures
{
    // Pure recognition code: positions are in metres relative to the head;
    // directions are unit vectors in its horizontal frame. No Unity runtime is needed.
    public struct V3
    {
        public float X, Y, Z;
        public V3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public float Length => (float)Math.Sqrt(X * X + Y * Y + Z * Z);
        public V3 Normalized => Length > 0 ? this * (1f / Length) : default;
        public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static V3 operator *(V3 a, float b) => new V3(a.X * b, a.Y * b, a.Z * b);
        public static float Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    }

    public struct HandSample
    {
        public V3 Position, Palm, IndexDirection, ArmDirection;
        public float Thumb, Index, Middle, Ring, Little;
        public bool Available;
        public bool Open => Index < .35f && Middle < .35f && Ring < .35f && Little < .35f;
        public bool Point => Index < .35f && Middle > .55f && Ring > .55f && Little > .55f;
    }

    public sealed class HoldGesture
    {
        private float elapsed, gap;
        public bool Active { get; private set; }
        public float Progress { get; private set; }
        public bool Step(bool inside, float dt, float duration = .5f, float releaseDelay = .12f)
        {
            if (inside)
            {
                gap = 0;
                elapsed += dt;
                Progress = duration > 0 ? Math.Min(1, elapsed / duration) : 1;
                if (elapsed >= duration) Active = true;
            }
            else
            {
                gap += dt;
                if (gap > releaseDelay) Reset();
            }
            return Active;
        }
        public void Reset() { elapsed = gap = Progress = 0; Active = false; }
    }

    public sealed class WheelGesture
    {
        private readonly HoldGesture hold = new HoldGesture();
        private int previousMode = -1;
        public bool Active => hold.Active;
        public float Progress => hold.Progress;
        public bool Step(HandSample hand, int mode, float dt)
        {
            if (mode != previousMode) { Reset(); previousMode = mode; }
            if (!hand.Available || (mode != 1 && mode != 2) || dt <= 0 || dt > .2f) { Reset(); return false; }
            // Hysteresis also covers the half-second acquisition, rather than
            // requiring every sample to remain in the narrow entry region.
            return hold.Step(Poses.Wheel(hand, mode, hold.Progress > 0), dt, .5f, .20f);
        }
        public void Reset() { hold.Reset(); previousMode = -1; }
    }

    public enum BookAction { None, Open, Close }
    public enum BookCue { None, Ready, Close }
    public struct BookGuidance
    {
        public BookCue Cue;
        public V3 LeftTarget, RightTarget;
        public float Progress;
    }

    public sealed class BookGesture
    {
        public const float PreparationDuration = .25f;
        private const float JoinDistance = .16f;
        private const float PalmOffset = .04f;
        private readonly HoldGesture joined = new HoldGesture();
        private bool ready, closingReady, wasShown, awaitingRelease;
        private float readyTime, previousDistance, poseGap;
        public bool Preview => ready;
        public BookGuidance Guidance { get; private set; }

        public BookAction Step(HandSample left, HandSample right, bool shown, float dt)
        {
            if (shown != wasShown)
            {
                Reset();
                wasShown = shown;
                awaitingRelease = true;
            }
            V3 separation = right.Position - left.Position;
            float distance = separation.Length;
            bool chest = left.Available && right.Available && left.Open && right.Open
                && AtChest(left.Position) && AtChest(right.Position);
            bool opposed = chest && V3.Dot(left.Palm, right.Palm) < -.5f;
            bool together = opposed && distance < JoinDistance;
            // Only extend the opening pose toward the facing palm, never behind either hand.
            if (!shown && opposed && !together && V3.Dot(left.Palm, separation) > 0
                && V3.Dot(right.Palm, separation) < 0)
                together = (separation + (right.Palm - left.Palm) * PalmOffset).Length < JoinDistance;
            if (awaitingRelease)
            {
                if (!together) awaitingRelease = false;
                return BookAction.None;
            }
            if (shown)
            {
                // Closing requires a real inward movement after the menu opened.
                if (chest && distance > .28f) closingReady = true;
                if (closingReady && together && previousDistance > distance)
                {
                    Reset(); awaitingRelease = true; return BookAction.Close;
                }
                if (!chest) closingReady = false;
            }
            else
            {
                if (joined.Step(together, dt, PreparationDuration)) ready = true;
                if (ready)
                {
                    readyTime += dt;
                    poseGap = chest ? 0 : poseGap + dt;
                    if (!left.Available || !right.Available || poseGap > .12f || readyTime > 4f)
                    {
                        Reset();
                        awaitingRelease = together;
                    }
                    else if (chest && distance > .30f && Math.Abs(left.Position.Y - right.Position.Y) < .18f
                        && left.Palm.Y > .4f && right.Palm.Y > .4f)
                    {
                        Reset(); awaitingRelease = true; return BookAction.Open;
                    }
                }
            }
            previousDistance = distance;
            Guidance = GetGuidance(left, right, shown);
            return BookAction.None;
        }

        private BookGuidance GetGuidance(HandSample left, HandSample right, bool shown)
        {
            if (awaitingRelease || !left.Available || !right.Available || !left.Open || !right.Open
                || !AtChest(left.Position) || !AtChest(right.Position)) return default;
            if ((!shown && !ready) || (shown && !closingReady)) return default;
            V3 center = (left.Position + right.Position) * .5f;
            return new BookGuidance
            {
                Cue = shown ? BookCue.Close : BookCue.Ready,
                LeftTarget = center + new V3(-.04f, 0, 0),
                RightTarget = center + new V3(.04f, 0, 0),
                Progress = 1
            };
        }

        private static bool AtChest(V3 p) => p.Y > -.65f && p.Y < -.15f && p.Z > .05f && p.Z < .65f;
        public void Reset()
        {
            joined.Reset(); ready = closingReady = wasShown = awaitingRelease = false;
            readyTime = previousDistance = poseGap = 0;
            Guidance = default;
        }
    }

    public sealed class SwipeGesture
    {
        public const float TrailDelay = .2f;
        private bool tracking, menuShown, trackingRightHand, nextStroke, moving;
        private V3 start;
        private float elapsed, cooldown, poseElapsed, poseGap, planeDepth;
        public bool PoseActive { get; private set; }
        public bool TrailReady => PoseActive && (nextStroke || menuShown || poseElapsed >= TrailDelay);
        public int StrokeVersion { get; private set; }
        public bool CompletedStroke => nextStroke;
        public V3 LineStart { get; private set; }
        public V3 LineEnd { get; private set; }
        public bool HasHorizontalMotion => Math.Abs(LineEnd.X - LineStart.X) >= .02f;
        // A straight swipe also crosses one outer grid node. Two nodes form a spell segment.
        public bool ShowTrail(FixedGridTrace spell) => TrailReady && HasHorizontalMotion
            && !(spell.Active && (spell.PointCount >= 2 || (spell.Accepting && spell.PointCount > 0)));
        public bool VerticalCancelled { get; private set; }
        private const float MaxVerticalDrift = .06f;
        public const float MinimumSwipeDistance = .60f;
        public BookAction Step(HandSample hand, bool shown, float dt, bool rightHand = false, V3? motionPosition = null, float bookWidth = 0)
        {
            V3 position = motionPosition ?? hand.Position;
            bool finite = GestureShape.Finite(position.X) && GestureShape.Finite(position.Y) && GestureShape.Finite(position.Z);
            if (!finite || !hand.Available || dt <= 0 || dt > .2f)
            {
                Reset();
                return BookAction.None;
            }
            bool continuing = tracking && menuShown == shown && trackingRightHand == rightHand;
            if (VerticalCancelled)
            {
                if (hand.Point && menuShown == shown && trackingRightHand == rightHand) return BookAction.None;
                Reset();
            }
            if (continuing && hand.Point && Math.Abs(position.Y - start.Y) > MaxVerticalDrift)
            {
                Reset();
                VerticalCancelled = true;
                return BookAction.None;
            }
            float margin = continuing ? .05f : 0;
            bool pose = hand.Point && hand.Position.Y > -.23f - margin && hand.Position.Y < .20f + margin
                && (continuing || (hand.Position.Z > .12f && hand.Position.Z < .8f));
            if (!pose)
            {
                poseGap += dt;
                if (!continuing || poseGap > .08f) Reset();
                return BookAction.None;
            }
            poseGap = 0;
            PoseActive = true;
            if (nextStroke) { StrokeVersion++; nextStroke = false; }
            if (!tracking || menuShown != shown || trackingRightHand != rightHand)
            {
                start = position; elapsed = cooldown = poseElapsed = 0;
                StrokeVersion++;
                tracking = true; menuShown = shown; trackingRightHand = rightHand;
                moving = false;
                planeDepth = position.Z;
            }
            poseElapsed += dt;
            cooldown = Math.Max(0, cooldown - dt);
            LineStart = new V3(start.X, start.Y, planeDepth);
            LineEnd = new V3(position.X, start.Y, planeDepth);
            V3 delta = position - start;
            if (Math.Abs(delta.X) >= .02f) moving = true;
            if (moving) elapsed += dt;
            if (elapsed > 1f)
            {
                Reset(); return BookAction.None;
            }
            float horizontal = rightHand ? -delta.X : delta.X;
            float swipeDistance = Math.Max(MinimumSwipeDistance, bookWidth + .05f);
            if (TrailReady && cooldown == 0 && ((!shown && horizontal <= -swipeDistance) || (shown && horizontal >= swipeDistance)))
            {
                // Begin the reverse gesture from this endpoint without requiring a pose reset.
                start = position; elapsed = 0; cooldown = .25f; menuShown = !shown;
                moving = false;
                // Render the completed stroke before beginning the reverse stroke next frame.
                nextStroke = true;
                return shown ? BookAction.Close : BookAction.Open;
            }
            return BookAction.None;
        }
        public void Reset() { VerticalCancelled = tracking = PoseActive = nextStroke = moving = false; elapsed = cooldown = poseElapsed = poseGap = 0; }
    }

    public sealed class ThumbClick
    {
        private bool armed;
        public bool Pressed { get; private set; }
        public void Step(float curl, bool pointing, out bool down, out bool up)
        {
            down = up = false;
            if (!pointing || float.IsNaN(curl) || float.IsInfinity(curl))
            {
                up = Pressed;
                Pressed = armed = false;
                return;
            }
            if (curl < .35f)
            {
                up = Pressed; Pressed = false; armed = true;
            }
            else if (armed && !Pressed && curl > .7f)
            {
                Pressed = true; down = true;
            }
        }
        public void Reset() { Pressed = armed = false; }
    }

    public sealed class ThumbScroll
    {
        private bool tracking;
        private float previous;
        public float Step(float curl, bool pointing, float dt)
        {
            if (!pointing || float.IsNaN(curl) || float.IsInfinity(curl) || dt <= 0 || dt > .2f) { Reset(); return 0; }
            if (!tracking) { tracking = true; previous = curl; return 0; }
            float delta = curl - previous;
            if (Math.Abs(delta) < .04f) return 0;
            previous = curl;
            // Input is angular motion, not a held pose: a resting thumb never scrolls.
            return -delta * .65f / dt;
        }
        public void Reset() { tracking = false; previous = 0; }
    }

    public sealed class CombinedClick
    {
        private bool nativeHeld, held, nativePriority;
        public void Step(bool nativeDown, bool nativeUp, bool nativeAllowed, bool gestureHeld,
            out bool down, out bool up)
        {
            // Native input remains usable while the thumb rests in its flexed
            // pose. OR-ing held states swallowed every subsequent trigger edge.
            bool pressed = nativeAllowed && nativeDown;
            bool released = nativeAllowed && nativeUp;
            if (pressed || released) nativePriority = true;
            if (pressed) nativeHeld = true;
            if (nativeUp || !nativeAllowed) nativeHeld = false;
            if (!nativeAllowed) nativePriority = false;
            bool now = nativeHeld || (!nativePriority && gestureHeld);
            down = pressed || (!held && now);
            up = released || (held && !now);
            held = now;
            // A thumb already held down cannot resume a synthetic press as soon
            // as the trigger is released. Require a real gesture release first.
            if (!nativeHeld && !gestureHeld) nativePriority = false;
        }
        public bool Reset()
        {
            bool released = held; nativeHeld = held = nativePriority = false; return released;
        }
    }

    public static class Poses
    {
        public static bool Wheel(HandSample hand, int mode, bool alreadyActive)
        {
            if (!hand.Available || !ValidCurl(hand.Index) || !ValidCurl(hand.Middle)
                || !ValidCurl(hand.Ring) || !ValidCurl(hand.Little)) return false;
            float alignment = alreadyActive ? .40f : .60f;
            float extended = alreadyActive ? .65f : .50f;
            if (mode == 1)
                return hand.Index < extended && hand.Middle < extended && hand.Ring < extended && hand.Little < extended
                    && hand.Palm.Z > alignment && hand.ArmDirection.Z > (alreadyActive ? .20f : .35f);
            if (mode == 2)
                return hand.Index < extended && (hand.Middle + hand.Ring + hand.Little) / 3f > (alreadyActive ? .30f : .45f)
                    && (hand.Middle + hand.Ring + hand.Little) / 3f - hand.Index > (alreadyActive ? .06f : .12f)
                    && Math.Min(hand.Middle, Math.Min(hand.Ring, hand.Little)) > (alreadyActive ? .10f : .20f)
                    && hand.IndexDirection.Y > alignment;
            return false;
        }
        private static bool ValidCurl(float value) => value >= 0 && value <= 1;
    }
}
