using System;

namespace ImmersiveGestures
{
    // Pure recognition code: coordinates are in metres relative to the head,
    // with a horizontal forward axis. No Unity runtime is needed to test it.
    public struct V3
    {
        public float X, Y, Z;
        public V3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public float Length => (float)Math.Sqrt(X * X + Y * Y + Z * Z);
        public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static V3 operator *(V3 a, float b) => new V3(a.X * b, a.Y * b, a.Z * b);
        public static float Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    }

    public struct HandSample
    {
        public V3 Position, Palm, IndexDirection;
        public float Thumb, Index, Middle, Ring, Little;
        public bool Available;
        public bool Open => Index < .35f && Middle < .35f && Ring < .35f && Little < .35f;
        public bool Point => Index < .35f && Middle > .55f && Ring > .55f && Little > .55f;
    }

    public sealed class HoldGesture
    {
        private float elapsed, gap;
        public bool Active { get; private set; }
        public bool Step(bool inside, float dt, float duration = .5f)
        {
            if (inside)
            {
                gap = 0;
                elapsed += dt;
                if (elapsed >= duration) Active = true;
            }
            else
            {
                gap += dt;
                if (gap > .12f) Reset();
            }
            return Active;
        }
        public void Reset() { elapsed = gap = 0; Active = false; }
    }

    public enum BookAction { None, Open, Close }

    public sealed class BookGesture
    {
        private readonly HoldGesture joined = new HoldGesture();
        private bool ready, closingReady, wasShown, awaitingRelease;
        private float readyTime, previousDistance;
        public bool Preview => ready;

        public BookAction Step(HandSample left, HandSample right, bool shown, float dt)
        {
            if (shown != wasShown)
            {
                Reset();
                wasShown = shown;
                awaitingRelease = true;
            }
            float distance = (left.Position - right.Position).Length;
            bool chest = left.Available && right.Available && left.Open && right.Open
                && AtChest(left.Position) && AtChest(right.Position);
            bool together = chest && distance < .16f && V3.Dot(left.Palm, right.Palm) < -.5f;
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
                if (joined.Step(together, dt)) ready = true;
                if (ready)
                {
                    readyTime += dt;
                    if (!chest || readyTime > 4f) Reset();
                    else if (distance > .30f && Math.Abs(left.Position.Y - right.Position.Y) < .18f
                        && left.Palm.Y > .4f && right.Palm.Y > .4f)
                    {
                        Reset(); awaitingRelease = true; return BookAction.Open;
                    }
                }
            }
            previousDistance = distance;
            return BookAction.None;
        }

        private static bool AtChest(V3 p) => p.Y > -.65f && p.Y < -.15f && p.Z > .05f && p.Z < .65f;
        public void Reset()
        {
            joined.Reset(); ready = closingReady = wasShown = awaitingRelease = false;
            readyTime = previousDistance = 0;
        }
    }

    public sealed class SwipeGesture
    {
        private bool tracking, menuShown;
        private V3 start;
        private float elapsed, cooldown;
        public bool PoseActive { get; private set; }
        public BookAction Step(HandSample left, bool shown, float dt)
        {
            bool pose = left.Available && left.Point && left.Position.Y > -.23f && left.Position.Y < .20f
                && left.Position.Z > .12f && left.Position.Z < .8f;
            if (!pose || dt <= 0 || dt > .2f)
            {
                Reset();
                return BookAction.None;
            }
            PoseActive = true;
            if (!tracking || menuShown != shown)
            {
                start = left.Position; elapsed = cooldown = 0;
                tracking = true; menuShown = shown;
            }
            elapsed += dt;
            cooldown = Math.Max(0, cooldown - dt);
            V3 delta = left.Position - start;
            if (elapsed > 1f || Math.Abs(delta.Y) > .12f || Math.Abs(delta.Z) > .18f)
            {
                tracking = false; PoseActive = false; return BookAction.None;
            }
            if (cooldown == 0 && ((!shown && delta.X < -.25f) || (shown && delta.X > .25f)))
            {
                // Begin the reverse gesture from this endpoint without requiring a pose reset.
                start = left.Position; elapsed = 0; cooldown = .25f; menuShown = !shown;
                return shown ? BookAction.Close : BookAction.Open;
            }
            return BookAction.None;
        }
        public void Reset() { tracking = PoseActive = false; elapsed = cooldown = 0; }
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
        private bool nativeHeld, held;
        public void Step(bool nativeDown, bool nativeUp, bool nativeAllowed, bool gestureHeld,
            out bool down, out bool up)
        {
            if (nativeDown && nativeAllowed) nativeHeld = true;
            if (nativeUp || !nativeAllowed) nativeHeld = false;
            bool now = nativeHeld || gestureHeld;
            down = !held && now;
            up = held && !now;
            held = now;
        }
        public bool Reset()
        {
            bool released = held; nativeHeld = held = false; return released;
        }
    }

    public static class Poses
    {
        public static bool Wheel(HandSample hand, int mode, bool alreadyActive)
        {
            if (!hand.Available) return false;
            float alignment = alreadyActive ? .65f : .82f;
            if (mode == 1)
                return hand.Open && hand.Palm.Z > alignment && hand.Position.Z > (alreadyActive ? .30f : .40f)
                    && hand.Position.Y > -.45f && hand.Position.Y < .25f;
            if (mode == 2)
                return hand.Point && hand.IndexDirection.Y > alignment && hand.Position.Y > -.10f;
            return false;
        }
    }
}
