using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;

namespace ImmersiveGestures
{
    public sealed class SpellBinding
    {
        public string SpellId = "";
        public string Pattern = "";
        public int Sign = -1; // -1 unassigned; 0 all fingers extended.
        public int ExtendedSign;
        public bool FingerRulesConfigured;
        public bool BlockNormalInput;
        public bool NormalInputConfigured;
        public SpellBinding Copy() => new SpellBinding
        {
            SpellId = SpellId,
            Pattern = Pattern,
            Sign = Sign,
            ExtendedSign = ExtendedSign, FingerRulesConfigured = FingerRulesConfigured,
            BlockNormalInput = BlockNormalInput,
            NormalInputConfigured = NormalInputConfigured
        };
    }

    public sealed class SpellBindings
    {
        public const string SlowTime = "$SlowTime";
        public static readonly string[] TelekinesisIds = { "$TKGrab", "$TKSpin", "$TKPull", "$TKRepel" };
        public int Version = 1;
        public List<SpellBinding> Items = new List<SpellBinding>();
        public static SpellBinding Default(string id)
        {
            var result = new SpellBinding { SpellId = id };
            switch (id)
            {
                case "Fire": result.Pattern = "81238"; result.Sign = 1 << 3; break;
                case "Lightning": case "Thunderbolt": result.Pattern = "65138"; result.Sign = 1 << 2; break;
                case "Gravity": result.Pattern = "9875315"; result.Sign = 0; break;
                case SlowTime: result.Pattern = "98729"; result.Sign = 3; break;
                case "$TKGrab": result.Sign = 7; result.FingerRulesConfigured = true; break;
                case "$TKSpin": result.Sign = 0; result.ExtendedSign = 16; result.FingerRulesConfigured = true; break;
                case "$TKPull": result.Sign = 8; result.FingerRulesConfigured = true; break;
                case "$TKRepel": result.Sign = 0; result.ExtendedSign = 8; result.FingerRulesConfigured = true; break;
            }
            return result;
        }
        public SpellBinding Get(string id)
        {
            var binding = Items.Find(b => b.SpellId == id);
            if (binding == null) { binding = Default(id); Items.Add(binding); }
            if (Array.IndexOf(TelekinesisIds,id)>=0 && !binding.FingerRulesConfigured) {
                int index=Array.IndexOf(TelekinesisIds,id);int[] oldDefaults={0,22,15,23};
                if(binding.Sign==oldDefaults[index]){var defaults=Default(id);binding.Sign=defaults.Sign;binding.ExtendedSign=defaults.ExtendedSign;}
                else binding.ExtendedSign=binding.Sign<0?0:(~binding.Sign)&31;
                binding.FingerRulesConfigured=true;
            }
            return binding;
        }
        public void ImportTelekinesis(Func<int, int?> legacyIndex)
        {
            for (int i = 0; i < TelekinesisIds.Length; i++)
            {
                string id = TelekinesisIds[i];
                if (Items.Exists(b => b.SpellId == id)) continue;
                var binding = Get(id);
                int? index = legacyIndex(i);
                if (index >= 0 && index <= 32) {
                    binding.Sign = index.Value - 1; binding.ExtendedSign = 0;
                    binding.FingerRulesConfigured = false; Get(id);
                }
            }
        }
        public static bool ValidPattern(string value) => value != null && value.Length <= 9
            && value.All(c => c >= '1' && c <= '9')
            && !value.Zip(value.Skip(1), (a, b) => a == b).Any(equal => equal);
        public static string StraightStroke(string pattern)
        {
            if (string.IsNullOrEmpty(pattern)) return "";
            var trace = new PatternTrace();
            foreach (char node in pattern) trace.Step(PatternTrace.Node(node - '0'), true, .1f);
            return trace.Step(default, false, .13f);
        }
        private static bool PatternsOverlap(string a, string b)
        {
            if (a.Length == 0 || b.Length == 0) return false;
            string expandedA = StraightStroke(a), expandedB = StraightStroke(b);
            return a == b || a == expandedB || b == expandedA || (expandedA.Length > 0 && expandedA == expandedB)
                ;
        }
        public void ImportTelekinesisNormalInputs(Func<int, int?> legacyIndex)
        {
            for (int i = 0; i < TelekinesisIds.Length; i++)
            {
                var binding = Get(TelekinesisIds[i]);
                if (binding.NormalInputConfigured) continue;
                binding.BlockNormalInput = legacyIndex(i) == 1;
                binding.NormalInputConfigured = true;
            }
        }
        public bool Assign(SpellBinding value, IEnumerable<string> available)
        {
            if (!ValidPattern(value.Pattern) || value.Sign < -1 || value.Sign > 31) return false;
            if (value.Pattern.Length > 0 && GestureShape.Template(value.Pattern).Length == 0) return false;
            var ids = new HashSet<string>(available, StringComparer.Ordinal);
            if (!ids.Contains(value.SpellId)) return false;
            if (!value.SpellId.StartsWith("$TK", StringComparison.Ordinal) && ids.Where(id => id != value.SpellId).Select(Get).Any(b =>
                PatternsOverlap(value.Pattern, b.Pattern) || (value.Sign >= 0 && b.Sign == value.Sign))) return false;
            var previous = Get(value.SpellId);
            if (value.ExtendedSign < 0 || value.ExtendedSign > 31 || (Math.Max(0,value.Sign)&value.ExtendedSign)!=0) return false;
            previous.Pattern = value.Pattern; previous.Sign = value.Sign;
            previous.ExtendedSign=value.ExtendedSign;previous.FingerRulesConfigured=value.FingerRulesConfigured;
            previous.BlockNormalInput = value.BlockNormalInput; previous.NormalInputConfigured = value.NormalInputConfigured;
            return true;
        }
        public string Match(string pattern, int sign, IEnumerable<string> available)
        {
            string match = null;
            foreach (string id in available.Distinct())
            {
                var binding = Get(id);
                bool matches = pattern != null ? pattern.Length > 0 && (binding.Pattern == pattern || StraightStroke(binding.Pattern) == pattern)
                    : sign >= 0 && binding.Sign == sign;
                if (!matches) continue;
                if (match != null) return null; // Never choose arbitrarily between conflicting assignments.
                match = id;
            }
            return match;
        }
        public string MatchShape(V3[] stroke, IEnumerable<string> available)
        {
            string match = null; float best = float.PositiveInfinity, second = float.PositiveInfinity;
            foreach (string id in available.Distinct())
            {
                float error = GestureShape.Error(stroke, GestureShape.Template(Get(id).Pattern));
                if (error < best) { second = best; best = error; match = id; }
                else if (error < second) second = error;
            }
            return best <= GestureShape.MaximumError && second - best >= GestureShape.MinimumMargin ? match : null;
        }
        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            using (var stream = File.Create(temporary)) new XmlSerializer(typeof(SpellBindings)).Serialize(stream, this);
            if (File.Exists(path)) File.Replace(temporary, path, path + ".bak");
            else File.Move(temporary, path);
        }
        public static SpellBindings Load(string path)
        {
            using (var stream = File.OpenRead(path))
            {
                var value = (SpellBindings)new XmlSerializer(typeof(SpellBindings)).Deserialize(stream);
                if (value.Version != 1 || value.Items == null || value.Items.Any(b => b == null || string.IsNullOrEmpty(b.SpellId)
                    || !ValidPattern(b.Pattern) || b.Sign < -1 || b.Sign > 31 || b.ExtendedSign<0 || b.ExtendedSign>31
                    || (Math.Max(0,b.Sign)&b.ExtendedSign)!=0)
                    || value.Items.Select(b => b.SpellId).Distinct().Count() != value.Items.Count) throw new InvalidDataException("Invalid spell bindings");
                return value;
            }
        }
        public static string SignText(int mask) => mask < 0 ? "-" : mask == 0 ? "0" :
            string.Join(" ", Enumerable.Range(0, 5).Where(i => (mask & (1 << i)) != 0).Select(i => (i + 1).ToString()).ToArray());
    }

    public sealed class PatternTrace
    {
        public static bool ControllerPointing(bool available, bool gripPressed, bool triggerPressed)
            => available && gripPressed && !triggerPressed;
        public static bool IsPointing(HandSample hand, bool tracked, float relaxedCurl)
        {
            if (!hand.Available || !ValidCurl(hand.Index) || !ValidCurl(hand.Middle) || !ValidCurl(hand.Ring) || !ValidCurl(hand.Little)) return false;
            if (tracked) return hand.Point;
            // Non-tracked inputs map trigger/grip to curl values with a device
            // baseline. Normalize that baseline before applying the same pose.
            if (!(relaxedCurl >= 0 && relaxedCurl < 1)) return false;
            float range = 1 - relaxedCurl;
            return (hand.Index - relaxedCurl) / range < .35f && (hand.Middle - relaxedCurl) / range > .55f
                && (hand.Ring - relaxedCurl) / range > .55f && (hand.Little - relaxedCurl) / range > .55f;
        }
        private static bool ValidCurl(float value) => value >= 0 && value <= 1;
        public const float Spacing = .10f, Radius = .028f;
        public string Digits { get; private set; } = "";
        public bool Active { get; private set; }
        public bool Accepting { get; private set; }
        private bool previousValid, overflow;
        private V3 previous;
        private int lastNode;
        private float gap, age;
        public static V3 Node(int number) => new V3(((number - 1) % 3 - 1) * Spacing, ((number - 1) / 3 - 1) * Spacing, 0);
        public void Append(int number)
        {
            if (number < 1 || number > 9 || Digits.EndsWith(number.ToString(), StringComparison.Ordinal)) return;
            if (Digits.Length == 9) { overflow = true; return; }
            Digits += number.ToString();
        }
        public string Step(V3 point, bool pointing, float dt)
        {
            Accepting = false;
            if (dt <= 0 || dt > .2f) { Reset(); return null; }
            if (!pointing)
            {
                if (!Active) return null;
                gap += dt;
                if (gap <= .12f) return null;
                string result = overflow ? "" : Digits;
                Reset(); return result;
            }
            if (!Active) { Active = true; Digits = ""; age = gap = 0; overflow = false; lastNode = 0; previousValid = false; }
            gap = 0; age += dt;
            if (age > 6f) { overflow = true; return null; }
            bool inPlane = Math.Abs(point.Z) < .12f && Math.Abs(point.X) < .24f && Math.Abs(point.Y) < .24f;
            if (!inPlane) { previousValid = false; lastNode = 0; return null; }
            V3 from = previousValid ? previous : point;
            V3 delta = point - from;
            // Subsample physical movement so a fast sweep still visits crossed nodes in order.
            int steps = Math.Max(1, (int)Math.Ceiling(delta.Length / .008f));
            for (int step = 0; step <= steps; step++)
            {
                V3 p = from + delta * (step / (float)steps);
                int node = 0;
                for (int n = 1; n <= 9; n++)
                {
                    V3 d = p - Node(n);
                    if (d.X * d.X + d.Y * d.Y <= Radius * Radius) { node = n; break; }
                }
                if (node != 0 && node != lastNode) Append(node);
                lastNode = node;
            }
            previous = point; previousValid = true; Accepting = !overflow;
            return null;
        }
        public void Reset() { Active = Accepting = previousValid = overflow = false; Digits = ""; lastNode = 0; gap = age = 0; }
    }

    public sealed class HandSignGesture
    {
        private int candidate = -1;
        private float elapsed;
        private float gap;
        private bool latched;
        public int HeldSign => latched ? candidate : -1;
        public static bool CanRecognize(HandSample hand, bool tracking)
            => tracking && hand.Available && hand.ArmDirection.Z > .35f && hand.Palm.Z > .65f;
        public static int Read(HandSample hand)
        {
            int mask = 0;
            for (int i = 0; i < 5; i++)
            {
                float value = i == 0 ? hand.Little : i == 1 ? hand.Ring : i == 2 ? hand.Middle : i == 3 ? hand.Index : hand.Thumb;
                if (float.IsNaN(value) || value < 0 || value > 1 || (value >= .35f && value <= .7f)) return -1;
                if (value > .7f) mask |= 1 << i;
            }
            return mask;
        }
        public int Step(HandSample hand, bool fingerTracking, float dt)
        {
            bool pose = CanRecognize(hand, fingerTracking);
            int mask = pose ? Read(hand) : -1;
            if (!pose || dt <= 0 || dt > .2f) { Reset(); return -1; }
            if (mask < 0) { gap += dt; if (gap > .08f) Reset(); return -1; }
            gap = 0;
            if (candidate != mask) { candidate = mask; elapsed = 0; latched = false; }
            elapsed += dt;
            if (!latched && elapsed >= .35f) { latched = true; return mask; }
            return -1;
        }
        public void ConfirmSelection(bool succeeded) { if (!succeeded) Reset(); }
        public bool ContinueCharge(HandSample hand, bool fingerTracking, float dt)
        {
            // While charging, shape changes end the old charge after a short grace.
            // A new spell still requires a fresh recognition hold.
            if (latched && CanRecognize(hand, fingerTracking) && dt > 0 && dt <= .2f)
            {
                gap = Read(hand) == candidate ? 0 : gap + dt;
                if (gap <= .08f) return true;
            }
            Reset(); return false;
        }
        public void Reset() { candidate = -1; elapsed = gap = 0; latched = false; }
    }

    // Combine physical trigger input with a held sign without letting either
    // source release the other. Mana and spell restrictions belong to the game.
    public sealed class SpellCastInput
    {
        public float NativeAxis { get; private set; }
        public bool Reserved { get; private set; }
        public bool NativePressActive { get; private set; }
        public void Observe(float axis)
        {
            NativeAxis = axis >= 0 && axis <= 1 ? axis : 0;
            if (NativeAxis == 0) Reserved = NativePressActive = false;
        }
        public void Reserve() { if (NativeAxis > 0 && !NativePressActive) Reserved = true; }
        public float Axis(bool signHeld) => signHeld ? 1f : Reserved ? 0 : NativeAxis;
        public float RouteNative(float axis, bool signContext, bool signHeld, bool casting = false)
        {
            Observe(axis);
            // Existing native casting takes precedence over entering a sign
            // pose. Never reserve its trigger or convert it into a release.
            if ((casting || NativePressActive) && !signHeld)
            {
                Reserved = false; NativePressActive = NativeAxis > 0; return NativeAxis;
            }
            // Classify a physical press once, rather than once per frame. A
            // temporary Fire rejection must not hand that press to a sign.
            // An independent trigger pressed during a sign charge also survives
            // releasing the sign; its original reserved trigger still does not.
            if (signHeld)
            {
                if (signContext) Reserve();
                else if (!Reserved && NativeAxis > 0) NativePressActive = true;
                return Axis(true);
            }
            if (signContext) Reserve();
            if (!Reserved && NativeAxis > 0) NativePressActive = true;
            return Axis(signHeld);
        }
    }
}
