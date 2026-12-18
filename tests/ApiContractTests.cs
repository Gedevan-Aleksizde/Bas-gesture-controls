using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

internal static partial class ApiContractTests
{
    private static int passed;
    private static IEnumerable<MemberInfo> References(MethodBase method)
    {
        var codes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(OpCode)).Select(f => (OpCode)f.GetValue(null))
            .ToDictionary(c => unchecked((ushort)c.Value));
        byte[] il = method.GetMethodBody().GetILAsByteArray();
        for (int offset = 0; offset < il.Length;)
        {
            ushort code = il[offset++];
            if (code == 0xfe) code = (ushort)(0xfe00 | il[offset++]);
            OpCode instruction = codes[code];
            if (instruction.OperandType == OperandType.InlineMethod || instruction.OperandType == OperandType.InlineField)
            {
                MemberInfo reference;
                try { reference = method.Module.ResolveMember(BitConverter.ToInt32(il, offset)); }
                catch (Exception error) { throw new InvalidOperationException("Cannot inspect " + method.DeclaringType.FullName + "." + method.Name + " token " + BitConverter.ToInt32(il, offset), error); }
                yield return reference;
            }
            switch (instruction.OperandType)
            {
                case OperandType.InlineNone: break;
                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar: offset++; break;
                case OperandType.InlineVar: offset += 2; break;
                case OperandType.InlineI8:
                case OperandType.InlineR: offset += 8; break;
                case OperandType.InlineSwitch:
                    offset += 4 + 4 * BitConverter.ToInt32(il, offset); break;
                default: offset += 4; break;
            }
        }
    }
    private static void Check(bool valid, string message)
    {
        if (!valid) throw new Exception(message);
        passed++;
    }
    public static int Main(string[] args)
    {
        try { Run(args); return 0; }
        catch (Exception error)
        {
            for (Exception current = error; current != null; current = current.InnerException)
                Console.Error.WriteLine(current.GetType().FullName + ": " + current.Message);
            return 1;
        }
    }
    private static void Run(string[] args)
    {
        string managed = Path.GetFullPath(args[0]);
        string pluginPath = Path.GetFullPath(args[1]);
        AppDomain.CurrentDomain.AssemblyResolve += (sender, eventArgs) =>
        {
            string name = new AssemblyName(eventArgs.Name).Name + ".dll";
            foreach (string directory in new[] { Path.GetDirectoryName(pluginPath), managed })
            {
                string file = Path.Combine(directory, name);
                if (File.Exists(file)) return Assembly.LoadFrom(file);
            }
            return null;
        };
        Assembly game = Assembly.LoadFrom(Path.Combine(managed, "ThunderRoad.dll"));
        Assembly plugin = Assembly.LoadFrom(pluginPath);
        string defaultsJson = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GestureDefaults.json"));
        var defaultsType = plugin.GetType("ImmersiveGestures.GestureDefaults", true);
        defaultsType.GetMethod("Load", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { Path.Combine(AppContext.BaseDirectory, "GestureDefaults.json") });
        using (var document = System.Text.Json.JsonDocument.Parse(defaultsJson))
        {
            string example = document.RootElement.GetProperty("exampleSpell").GetString();
            var bindingsType = plugin.GetType("ImmersiveGestures.SpellBindings", true);
            object preset = bindingsType.GetMethod("Default").Invoke(null, new object[] { example });
            Check((string)preset.GetType().GetField("Pattern").GetValue(preset) == (string)bindingsType.GetProperty("DefaultExamplePattern").GetValue(null), "Built net472 DLL loads the same JSON definition for defaults and example icons");
        }
        var jsonConvert = Assembly.LoadFrom(Path.Combine(managed, "Newtonsoft.Json.dll")).GetType("Newtonsoft.Json.JsonConvert", true);
        object plainDefaults = jsonConvert.GetMethods().Single(m => m.Name == "DeserializeObject" && !m.IsGenericMethod && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(string))
            .Invoke(null, new object[] { defaultsJson });
        Check(!game.GetType("ThunderRoad.CatalogData", true).IsInstanceOfType(plainDefaults), "Game catalog treats plain defaults JSON as configuration rather than a catalog override");
        FingerRenderingTests(game, plugin);
        MenuContracts(game, plugin, managed);
        var spellName = plugin.GetType("ImmersiveGestures.AvailableSpell", true).GetProperty("Name", BindingFlags.NonPublic | BindingFlags.Instance);
        Check(References(spellName.GetGetMethod(true)).Any(m => m.Name == "TryGetLocalization"), "Spell labels resolve native localization tokens");
        var nativeText = game.GetType("ThunderRoad.UIText", true);
        Check(nativeText.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .Where(m => m.DeclaringType == nativeText && m.GetMethodBody() != null)
            .Any(m => References(m).Any(r => r.Name == "TryGetLocalization")), "Spell labels use the same localization path as native UI text");
        Type control = game.GetType("ThunderRoad.PlayerControl", true);
        foreach (var contract in new[] {
            new { Name = "SpellSelection", Return = typeof(bool), Parameters = new[] { "side", "active" } },
            new { Name = "ToggleMenu", Return = typeof(void), Parameters = new[] { "show", "isChainAction", "parentObject" } },
            new { Name = "ScrollUI", Return = typeof(bool), Parameters = new[] { "side", "axis" } }
        })
        {
            MethodInfo method = control.GetMethod(contract.Name);
            Check(method != null && method.ReturnType == contract.Return, contract.Name + " return signature");
            foreach (string name in contract.Parameters)
                Check(method.GetParameters().Any(p => p.Name == name), contract.Name + " missing " + name);
        }
        foreach (string typeName in new[] { "InputSteamVR", "InputXR" })
        {
            Type type = game.GetType("ThunderRoad." + typeName, true);
            MethodInfo method = type.GetMethod("Update", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            Check(method != null && method.GetParameters().Length == 0, typeName + " input hook");
        }
        Type pointer = game.GetType("ThunderRoad.Pointer", true);
        Check(pointer.GetField("isPointingUI")?.FieldType == typeof(bool), "UI pointer state");
        foreach (string name in new[] { "uiClickDown", "uiClickUp" })
            Check(control.GetField(name)?.FieldType == typeof(bool), name);
        Type module = game.GetType("ThunderRoad.PointerInputModule", true);
        Check(module.GetMethod("Process")?.ReturnType == typeof(void), "UI process hook");
        Check(module.GetMethod("ClearSelection") != null, "UI cleanup");
        Type hand = game.GetType("ThunderRoad.PlayerControl+Hand", true);
        foreach (string name in new[] { "thumbCurl", "indexCurl", "middleCurl", "ringCurl", "littleCurl" })
            Check(hand.GetField(name)?.FieldType == typeof(float), "Finger input " + name);
        Type ragdollHand = game.GetType("ThunderRoad.RagdollHand", true);
        Check(ragdollHand.GetProperty("PalmDir")?.PropertyType.FullName == "UnityEngine.Vector3", "Game palm direction API");
        Type runtime = plugin.GetType("ImmersiveGestures.GestureRuntime", true);
        Type menu = game.GetType("ThunderRoad.UIPlayerMenu", true);
        Check(menu.GetField("handSide")?.FieldType.FullName == "ThunderRoad.Side", "Menu hand selected by game settings");
        Check(References(runtime.GetMethod("Tick", BindingFlags.NonPublic | BindingFlags.Instance))
            .Any(m => m.DeclaringType == menu && m.Name == "handSide"), "Swipe follows the current menu hand");
        var trailReferences = References(runtime.GetMethod("SetSwipeTrail", BindingFlags.NonPublic | BindingFlags.Instance)).ToArray();
        Check(References(runtime.GetMethod("StepSwipe", BindingFlags.NonPublic | BindingFlags.Instance)).Any(m => m.Name == "get_HasContact"), "Touch contact cannot simultaneously start a menu swipe");
        Check(trailReferences.Any(m => m.DeclaringType.FullName == "ThunderRoad.Player" && m.Name == "GetHand")
            && !trailReferences.Any(m => m.Name == "handLeft"), "Trail follows selected hand rather than fixed left hand");
        var sampleReferences = References(runtime.GetMethod("Sample", BindingFlags.NonPublic | BindingFlags.Static)).ToArray();
        Check(sampleReferences.Any(m => m.DeclaringType == ragdollHand && m.Name == "get_PalmDir"),
            "Sample must use the game's palm normal; axisPalm points along a different axis");
        Check(!sampleReferences.Any(m => m.DeclaringType == ragdollHand && m.Name == "axisPalm"), "Legacy axisPalm must not drive recognition");
        Check(sampleReferences.Any(m => m.DeclaringType == ragdollHand && m.Name == "get_PointDir"), "Wheel pointing uses the stable hand axis");
        Check(!sampleReferences.Any(m => m.Name == "proximal"), "Wheel direction must not depend on animated finger bones");
        Check(sampleReferences.Any(m => m.Name == "upperArmPart") && sampleReferences.Any(m => m.Name == "animation"),
            "Arm direction starts at the shoulder bone");
        Check(sampleReferences.Any(m => m.Name == "GetShoulderCenter"), "Missing shoulder bone has a game API fallback");
        Check(sampleReferences.Any(m => m.Name == "ArmDirection"), "Runtime provides normalized arm direction to recognition");
        Type finger = ragdollHand.GetField("fingerIndex")?.FieldType;
        Check(finger?.GetField("tip")?.FieldType.FullName == "UnityEngine.Transform", "Index fingertip for swipe feedback");
        Type trail = plugin.GetType("ImmersiveGestures.SwipeTrail", true);
        Type renderer = trail.GetField("renderer", BindingFlags.NonPublic | BindingFlags.Instance)?.FieldType;
        Check(renderer?.FullName == "UnityEngine.LineRenderer", "Straight segment feedback renderer");
        foreach (string property in new[] { "positionCount", "useWorldSpace" })
            Check(renderer?.GetProperty(property)?.CanWrite == true, "Trail feedback " + property);
        Check(renderer?.GetMethods().Any(m => m.Name == "SetPosition") == true, "Explicit feedback vertices");
        var lineShow = References(trail.GetMethod("Show", BindingFlags.NonPublic | BindingFlags.Instance)).ToArray();
        var lineSetup = References(trail.GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance).Single()).ToArray();
        Check(lineSetup.Any(m => m.Name == "set_alignment") && lineSetup.Any(m => m.Name == "set_widthCurve")
            && lineSetup.Any(m => m.Name == "Constant" && m.DeclaringType.Name == "AnimationCurve"),
            "Gesture trails explicitly configure alignment and a constant width curve");
        Check(lineShow.Any(m => m.Name == "set_widthMultiplier")
            && !lineShow.Any(m => m.Name == "set_startWidth" || m.Name == "set_endWidth" || m.Name == "set_widthCurve"),
            "Gesture trail updates scale the whole stroke uniformly");
        Check(lineShow.Any(m => m.Name == "SetPosition") && lineShow.Any(m => m.Name == "TransformPoint"), "Line vertices use their source coordinate frame");
        Check(trailReferences.Any(m => m.Name == "get_LineStart") && trailReferences.Any(m => m.Name == "get_LineEnd"), "Menu line draws the exact endpoints used by recognition");
        Type script = plugin.GetType("ImmersiveGestures.GestureScript", true);
        Array normalInput = (Array)script.GetMethod("NormalInputValues").Invoke(null, null);
        Check(normalInput.Length == 2, "Normal input has enabled/disabled choices");
        Check((bool)normalInput.GetValue(0).GetType().GetField("boolValue").GetValue(normalInput.GetValue(0)) == false,
            "Enabled preserves saved false values");
        Check((bool)normalInput.GetValue(1).GetType().GetField("boolValue").GetValue(normalInput.GetValue(1)) == true,
            "Disabled preserves saved true values");
        Type preview = plugin.GetType("ImmersiveGestures.BookPreview", true);
        Check(References(preview.GetMethod("Loaded", BindingFlags.NonPublic | BindingFlags.Instance)).Any(m => m.Name == "get_sharedMesh"), "Book preview reuses native meshes");
        Check(References(preview.GetMethod("Loaded", BindingFlags.NonPublic | BindingFlags.Instance)).Any(m => m.Name == "get_sharedMaterials"), "Book preview reuses native textured materials");
        var bookVisualPolicy = preview.GetMethod("ShouldCopyVisual", BindingFlags.NonPublic | BindingFlags.Static);
        var shadowMode = bookVisualPolicy.GetParameters()[1].ParameterType;
        Check((bool)bookVisualPolicy.Invoke(null, new object[] { true, Enum.Parse(shadowMode, "Off"), false }), "Native Book_01 visible renderer is copied");
        Check(!(bool)bookVisualPolicy.Invoke(null, new object[] { true, Enum.Parse(shadowMode, "ShadowsOnly"), false }), "Native Book_01 ShadowProxy never becomes a visible surface");
        Check(!(bool)bookVisualPolicy.Invoke(null, new object[] { false, Enum.Parse(shadowMode, "On"), false }), "Disabled imbue mesh stays hidden");
        Check(!(bool)bookVisualPolicy.Invoke(null, new object[] { true, Enum.Parse(shadowMode, "Off"), true }), "Lower LOD meshes cannot overlay the visible book");
        var bookCopy = References(preview.GetMethod("Loaded", BindingFlags.NonPublic | BindingFlags.Instance)).ToArray();
        foreach (string property in new[] { "get_additionalVertexStreams", "GetPropertyBlock", "SetPropertyBlock", "get_receiveShadows" })
            Check(bookCopy.Any(m => m.Name == property), "Book preview retains native renderer state: " + property);
        Check(!bookCopy.Any(m => m.DeclaringType.FullName == "UnityEngine.Material" && m.Name == ".ctor"), "Book preview never substitutes a generated material");
        Check(runtime.GetField("bookGuide", BindingFlags.NonPublic | BindingFlags.Instance)?.FieldType.Name == "BookGuide",
            "Runtime owns book guidance renderer");
        var uiGate = runtime.GetProperty("CanUseUI", BindingFlags.NonPublic | BindingFlags.Static);
        Check(uiGate != null && !References(uiGate.GetGetMethod(true)).Any(m => m.DeclaringType.FullName == "ThunderRoad.Player"),
            "UI gestures do not require a spawned Player or creature");
        var selector = References(runtime.GetMethod("SelectDirectSpell", BindingFlags.NonPublic | BindingFlags.Instance)).ToArray();
        Check(selector.Any(m => m.DeclaringType.FullName == "ThunderRoad.SpellCaster" && m.Name == "LoadSpell"), "Direct selection uses native spell loading");
        Check(selector.Any(m => m.DeclaringType == control && m.Name == "UsePower"), "Slow motion uses the native power action");
        Type panel = plugin.GetType("ImmersiveGestures.SpellGesturePanel", true);
        Type iconGraphic = plugin.GetType("ImmersiveGestures.GestureIconGraphic", true);
        Check(iconGraphic.BaseType.FullName == "UnityEngine.UI.MaskableGraphic", "Registered states use vector graphics that inherit UI clipping");
        var rowReferences = References(panel.GetMethod("RefreshRows", BindingFlags.NonPublic | BindingFlags.Instance)).ToArray();
        Check(rowReferences.Any(m => m.DeclaringType == iconGraphic && m.Name == "Pattern")
            && rowReferences.Any(m => m.DeclaringType == iconGraphic && m.Name == "Hand")
            && !rowReferences.Any(m => m.Name == "SignText" || m.Name == "SignDisplay" || m.Name == "Display"),
            "List rows show saved paths and hand shapes instead of numeric assignment strings");
        var draftReferences = References(panel.GetMethod("RefreshDraft", BindingFlags.NonPublic | BindingFlags.Instance)).ToArray();
        Check(draftReferences.Any(m => m.Name == "handDiagram") && draftReferences.Any(m => m.Name == "fingerButtons")
            && draftReferences.Any(m => m.DeclaringType == iconGraphic && m.Name == "Hand"), "Hand signs are edited on the physical hand diagram");
        Type ui = plugin.GetType("ImmersiveGestures.SpellUI", true);
        var labelReferences = References(ui.GetMethod("Text", BindingFlags.NonPublic | BindingFlags.Static)).ToArray();
        foreach (string property in new[] { "set_enableAutoSizing", "set_fontSizeMin", "set_fontSizeMax", "set_overflowMode" })
            Check(labelReferences.Any(m => m.Name == property), "Localized UI labels are constrained by " + property);
        Check(References(ui.GetMethod("Icon", BindingFlags.NonPublic | BindingFlags.Static)).Any(m => m.Name == "set_raycastTarget"),
            "Read-only icons cannot steal row or button pointer input");
        var meshReferences = References(iconGraphic.GetMethod("OnPopulateMesh", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly)).ToArray();
        Check(meshReferences.Any(m => m.Name == "AddVert") && meshReferences.Any(m => m.Name == "AddTriangle"), "Icon shapes generate actual UI mesh geometry");
        var panelOpen = References(panel.GetMethod("Open", BindingFlags.NonPublic | BindingFlags.Instance)).ToArray();
        var openingInput = panel.GetMethod("OpeningInputCleared", BindingFlags.NonPublic | BindingFlags.Static);
        bool ReadyForPractice(float elapsed, bool touching) =>
            (bool)openingInput.Invoke(null, new object[] { elapsed, touching });
        Check(!ReadyForPractice(0f, false) && !ReadyForPractice(.1f, false), "Opening input cannot trigger recognition");
        Check(!ReadyForPractice(1f, true) && ReadyForPractice(1f, false), "A held opening touch must end before recognition starts");
        Check(panelOpen.Any(m => m.Name == "checking"), "Editors reset the check lock when opened");
        var nextMethod = panel.GetMethod("NextMethod", BindingFlags.NonPublic | BindingFlags.Static);
        var hintKey = panel.GetMethod("HintKey", BindingFlags.NonPublic | BindingFlags.Static);
        string Hint(bool sign, bool empty) =>
            (string)hintKey.Invoke(null, new object[] { sign, empty });
        Check(Hint(false, false) == null && Hint(true, true) == null && Hint(false, true) == "TapDots", "Only empty patterns prompt for taps");
        var volume = panel.GetMethod("InTestVolume", BindingFlags.NonPublic | BindingFlags.Static);
        bool Inside(float x, float z) => (bool)volume.Invoke(null, new object[] { x, 0f, z });
        Check(Inside(.125f, -.10f) && Inside(0, 0) && Inside(.125f, .02f) && !Inside(0, -.2f) && !Inside(.2f, -.1f), "Check strokes reach the visible grid and tolerate depth drift");
        var palmX = panel.GetMethod("PalmX", BindingFlags.NonPublic | BindingFlags.Static);
        float Palm(int mode, bool left, bool sign = false) => (float)palmX.Invoke(null, new object[] { mode, left, sign });
        Check(Palm(3,true) == 107 && Palm(3,false) == 143 && Palm(4,true) == 182 && Palm(4,false) == 218, "Both columns reserve stable left and right palm slots");
        Check(Palm(0,true) == Palm(3,true) && Palm(0,false,true) == Palm(4,false), "Inactive palm starts over its proposed method");
        var visibleRows = panel.GetMethod("VisibleRows", BindingFlags.NonPublic | BindingFlags.Static);
        foreach (int count in new[] { 0, 1, 4, 6, 7, 8, 20 })
            Check((int)visibleRows.Invoke(null, new object[] { count, false }) == Math.Min(count, 7), "Spell list fits " + count + " entries");
        Check(panel.GetField("recordPattern", BindingFlags.NonPublic | BindingFlags.Instance) == null, "No recording button in the editor");
        var editable = References(panel.GetMethod("SetEditable", BindingFlags.NonPublic | BindingFlags.Static)).ToArray();
        Check(editable.Any(m => m.Name == "set_disabledColor") && editable.Any(m => m.Name == "set_interactable"), "Read-only buttons are visibly disabled");
        Check(panel.GetField("openHandButton", BindingFlags.NonPublic | BindingFlags.Instance) == null, "No open-hand shortcut");
        int Next(int mode, bool sign = false, bool patterns = true, bool signs = true) =>
            (int)nextMethod.Invoke(null, new object[] { mode, sign, patterns, signs });
        Check(Next(3) == 4 && Next(4) == 3, "Palm switches the active method");
        Check(Next(0) == 3 && Next(0, true) == 4, "Inactive hand prefers the edited method");
        Check(Next(3, signs: false) == 0 && Next(4, patterns: false) == 0 && Next(0, false, false, false) == 0, "Respect disabled methods");
        Check(Next(3, patterns: false) == 4 && Next(4, signs: false) == 3, "Recover from disabled method");
        var toggle = References(panel.GetMethod("ToggleHand", BindingFlags.NonPublic | BindingFlags.Instance)).ToArray();
        Check(toggle.Any(m => m.Name == "SetModOption") && toggle.Any(m => m.Name == "SelectionIndex")
            && toggle.Any(m => m.Name == "waitingForOpeningInput") && !toggle.Any(m => m.Name == "Save"), "Palm persists method independently of bindings");
        Check(panelOpen.Any(m => m.DeclaringType == module && m.Name == "SetupCanvasWithUICamera"), "Configuration canvas uses the native pointer camera");
        Type[] castArguments = { game.GetType("ThunderRoad.SpellCastData", true) };
        Check(game.GetType("ThunderRoad.SpellCaster", true).GetMethod("LoadSpell", castArguments) != null, "LoadSpell game signature");
        Check(control.GetMethod("UsePower", new[] { typeof(bool) }) != null, "Power button game signature");
        Type tk = game.GetType("ThunderRoad.Skill.SpellPower.SpellTelekinesis", true);
        var tkUpdate = References(runtime.GetMethod("UpdateTelekinesis", BindingFlags.NonPublic | BindingFlags.Instance)).ToArray();
        foreach (string method in new[] { "TelekinesisGrab", "TelekinesisPull", "TelekinesisRepel" })
            Check(tkUpdate.Any(m => m.DeclaringType == control && m.Name == method), "TK gestures use native " + method);
        Check(tkUpdate.Any(m => m.DeclaringType == tk && m.Name == "SetSpinMode"), "TK gestures retain native spin skill checks");
        Check(tkUpdate.Any(m => m.Name == "SupportsFingerTracking") && tkUpdate.Any(m => m.Name == "DisableFingerTracking"), "TK signs require active finger tracking");
        var tkReset = References(runtime.GetMethod("ResetTelekinesis", BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(int) }, null)).ToArray();
        Check(tkReset.Any(m => m.DeclaringType == tk && m.Name == "TryRelease"), "Reset releases only gesture-owned TK through native API");
        foreach (string method in new[] { "TelekinesisGrab", "TelekinesisRelease", "TelekinesisToogleSpin", "TelekinesisPull", "TelekinesisRepel", "TelekinesisAxis" })
            Check(control.GetMethods().Any(m => m.Name == method && m.ReturnType == typeof(bool)), "TK input hook signature " + method);
        var directReferences = References(runtime.GetMethod("UpdateDirectSpells", BindingFlags.NonPublic | BindingFlags.Instance)).ToArray();
        Check(directReferences.Any(m => m.DeclaringType == script && m.Name == "DirectEnabled"), "Global switches gate and reset live direct recognition");
        Check(directReferences.Any(m => m.DeclaringType == script && m.Name == "DirectInputAllowed"), "Direct recognition distinguishes patterns from tracked hand signs");
        var inputAllowed = script.GetMethod("DirectInputAllowed");
        foreach (bool supported in new[] { false, true }) foreach (bool disabled in new[] { false, true })
            {
                Check((bool)inputAllowed.Invoke(null, new object[] { 3, supported, disabled }), "Nine-point gestures work independently of finger tracking");
                Check((bool)inputAllowed.Invoke(null, new object[] { 4, supported, disabled }) == (supported && !disabled), "Hand signs still require active supported tracking");
            }
        var pointingReferences = References(runtime.GetMethod("PatternPointing", BindingFlags.NonPublic | BindingFlags.Static)).ToArray();
        Check(pointingReferences.Any(m => m.Name == "gripPressed") && pointingReferences.Any(m => m.Name == "usePressed")
            && pointingReferences.Any(m => m.Name == "ControllerPointing") && pointingReferences.Any(m => m.Name == "IsPointing"), "Untracked pointing uses actual grip/trigger button state and tracked pointing uses finger input");
        Check(directReferences.Any(m => m.Name == "PatternPointing"), "Gameplay uses controller-compatible pattern pointing");
        var panelTick = References(panel.GetMethod("Tick", BindingFlags.NonPublic | BindingFlags.Instance)).ToArray();
        Check(panelTick.Any(m => m.Name == "get_PracticeInputAllowed") && panelTick.Any(m => m.Name == "PatternPointing"), "Practice follows the live controller policy");
        var practiceInput = References(panel.GetProperty("PracticeInputAllowed", BindingFlags.NonPublic | BindingFlags.Instance).GetMethod).ToArray();
        Check(practiceInput.Any(m => m.Name == "DirectInputAllowed") && practiceInput.Any(m => m.Name == "signMode"), "Only sign practice rejects untracked controllers");
        Check(panelTick.Any(m => m.Name == "ShowMatch") && !panelTick.Any(m => m.Name == "Sign" || m.Name == "ExtendedSign"),
            "Live recognition cannot write a hand sign into an editable binding");
        Check(directReferences.Any(m => m.Name == "ConfirmSelection")
            && runtime.GetMethod("SelectDirectSpell", BindingFlags.NonPublic | BindingFlags.Instance).ReturnType == typeof(bool), "Native selection result controls sign latching");
        Check(directReferences.Any(m => m.Name == "BeginSpellCharge") && directReferences.Any(m => m.Name == "UpdateSpellCharge"), "Sign selection starts and maintains native charging");
        var chargeUpdate = References(runtime.GetMethod("UpdateSpellCharge", BindingFlags.Instance | BindingFlags.NonPublic)).ToArray();
        Check(chargeUpdate.Any(m => m.Name == "get_HeldSign") && chargeUpdate.Any(m => m.Name == "OwnsSpellCharge"), "Charge lifetime follows the confirmed sign and exact caster ownership");
        Check(chargeUpdate.Any(m => m.Name == "CastGesture"), "No low-mana precheck replaces a native cast attempt");
        Type inputHooks = plugin.GetType("ImmersiveGestures.InputHooks", true);
        var castGesture = References(inputHooks.GetMethod("CastGesture", BindingFlags.Static | BindingFlags.NonPublic)).ToArray();
        Check(castGesture.Any(m => m.DeclaringType == control && m.Name == "Cast"), "Sign charging uses PlayerControl.Cast");
        Type inputHand = control.GetNestedType("Hand", BindingFlags.Public);
        Type castScope = plugin.GetType("ImmersiveGestures.GestureCastScope", true);
        var scopeConstructor = castScope.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            new[] { inputHand, typeof(bool), typeof(bool) }, null);
        FieldInfo gripPressed = inputHand.GetField("gripPressed"), castPressed = inputHand.GetField("castPressed");
        object liveInput = RuntimeHelpers.GetUninitializedObject(inputHand);
        gripPressed.SetValue(liveInput, true); castPressed.SetValue(liveInput, true);
        using (var scope = (IDisposable)scopeConstructor.Invoke(new[] { liveInput, (object)true, true }))
        {
            Check(!(bool)gripPressed.GetValue(liveInput) && !(bool)castPressed.GetValue(liveInput), "Owned sign provides the native start edge and clears only its empty-grip gate");
            castPressed.SetValue(liveInput, true); // Native Cast records the press.
            castScope.GetMethod("Complete", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(scope, null);
        }
        Check((bool)gripPressed.GetValue(liveInput) && (bool)castPressed.GetValue(liveInput), "Native press survives while physical grip state is restored");
        using (var scope = (IDisposable)scopeConstructor.Invoke(new[] { liveInput, (object)true, false }))
        {
            Check((bool)castPressed.GetValue(liveInput), "Steady charging does not create a repeated native press edge");
            castScope.GetMethod("Complete", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(scope, null);
        }
        using (var scope = (IDisposable)scopeConstructor.Invoke(new[] { liveInput, (object)false, true }))
            Check((bool)gripPressed.GetValue(liveInput), "A held object never receives an empty-grip bypass");
        Check((bool)gripPressed.GetValue(liveInput) && (bool)castPressed.GetValue(liveInput), "Failed native calls restore both input flags");
        Check(castGesture.Any(m => m.DeclaringType == castScope), "Production CastGesture uses the tested input adaptation scope");
        var nativeCast = References(control.GetMethod("Cast")).ToArray();
        Check(nativeCast.Any(m => m.Name == "Fire") && nativeCast.Any(m => m.Name == "FireAxis"), "Native cast forwards press and axis to game spell processing");
        var castPrefix = References(inputHooks.GetMethod("CastPrefix", BindingFlags.Static | BindingFlags.NonPublic)).ToArray();
        Check(castPrefix.Any(m => m.Name == "RouteNative") && castPrefix.Any(m => m.Name == "OwnsSpellCharge")
            && castPrefix.Any(m => m.Name == "SpellSignContext"), "Shared index trigger is routed before it can start an old spell");
        Check(Array.FindIndex(directReferences, m => m.Name == "SpellSelectionBlocked") >= 0 && Array.FindIndex(directReferences, m => m.Name == "SpellSelectionBlocked")
            < Array.FindIndex(directReferences, m => m.Name == "PrepareSpellSignTrigger"), "Existing charging is detected before reserving input");
        var reservation = References(inputHooks.GetMethod("PrepareSpellSignTrigger", BindingFlags.Static | BindingFlags.NonPublic)).ToArray();
        Check(reservation.Any(m => m.Name == "SpellSelectionBlocked") && !reservation.Any(m => m.Name == "CastGesture" || m.Name == "allowThrow"),
            "Entering a sign never stops or changes an existing charge");
        Check(castPrefix.Any(m => m.Name == "SpellSelectionBlocked"), "Hardware trigger routing preserves an already charging spell");
        var selectionGate = References(runtime.GetMethod("SpellSelectionBlocked", BindingFlags.Instance | BindingFlags.NonPublic)).ToArray();
        foreach (string state in new[] { "isFiring", "isMerging", "NativeCastHeld", "OwnsSpellCharge" })
            Check(selectionGate.Any(m => m.Name == state), "Spell selection lock covers " + state);
        Check(References(inputHooks.GetMethod("NativeCastHeld", BindingFlags.Static | BindingFlags.NonPublic))
            .Any(m => m.Name == "get_NativePressActive"), "Selection uses the physical press lifetime, independent of caster firing state");
        Check(Array.FindIndex(selector, m => m.Name == "SpellSelectionBlocked") >= 0 && Array.FindIndex(selector, m => m.Name == "SpellSelectionBlocked") < Array.FindIndex(selector, m => m.Name == "LoadSpell")
            && Array.FindIndex(selector, m => m.Name == "SpellSelectionBlocked") < Array.FindIndex(selector, m => m.Name == "UsePower"),
            "Final selection guard precedes both spell loading and power actions");
        Check(References(runtime.GetMethod("SpellSignContext", BindingFlags.Instance | BindingFlags.NonPublic)).Any(m => m.Name == "SpellSelectionBlocked"),
            "Already charging native input cannot enter sign trigger reservation");
        var continuation = References(runtime.GetMethod("ContinueSpellSignCharge", BindingFlags.Instance | BindingFlags.NonPublic)).ToArray();
        Check(directReferences.Any(m => m.Name == "ContinueSpellSignCharge")
            && continuation.Any(m => m.Name == "UpdateSpellCharge") && continuation.Any(m => m.Name == "ReleaseSpellCharge")
            && continuation.Any(m => m.Name == "ContinueCharge")
            && !continuation.Any(m => m.Name == "SelectDirectSpell" || m.Name == "LoadSpell" || m.Name == "Match" || m.Name == "Step"),
            "An owned charge can continue or end without selecting a different spell");
        var gripCallback = game.GetType("ThunderRoad.SpellCaster").GetMethod("OnControllerButtonPress", BindingFlags.Instance | BindingFlags.NonPublic);
        Check(gripCallback != null && gripCallback.GetParameters()[0].ParameterType == game.GetType("ThunderRoad.PlayerControl+Hand+Button")
            && gripCallback.GetParameters()[1].ParameterType == typeof(bool), "Grip cancellation hook matches the actual game callback");
        Check(References(gripCallback).Any(m => m.Name == "endOnGrip") && References(gripCallback).Any(m => m.Name == "Fire"),
            "Native grip callback can end a charging spell");
        var gripPrefix = References(inputHooks.GetMethod("CastingGripPrefix", BindingFlags.Static | BindingFlags.NonPublic)).ToArray();
        Check(gripPrefix.Any(m => m.Name == "ProtectSignChargeFromGrip") && gripPrefix.Any(m => m.Name == "endOnGrip"),
            "Grip protection only handles native charge cancellation");
        var gripProtection = References(runtime.GetMethod("ProtectSignChargeFromGrip", BindingFlags.Instance | BindingFlags.NonPublic)).ToArray();
        foreach (string state in new[] { "OwnsSpellCharge", "chargingCasters", "grabbedHandle", "nearestInteractable", "isGripping", "CanMaintainCharge" })
            Check(gripProtection.Any(m => m.Name == state), "Sign charge grip protection checks " + state);
        var resetDirect = References(runtime.GetMethod("ResetDirectSpell", BindingFlags.Instance | BindingFlags.NonPublic)).ToArray();
        Check(resetDirect.Any(m => m.Name == "ReleaseSpellCharge"), "Gesture resets release their charging input");
        Check(directReferences.Any(m => m.Name == "get_Accepting")
            && directReferences.Any(m => m.DeclaringType.FullName == "ImmersiveGestures.SwipeTrail" && m.Name == "Show"), "Magic trace feedback follows actual input acceptance");
        Check(directReferences.Any(m => m.Name == "get_Points") && directReferences.Any(m => m.Name == "get_Points"), "In-play feedback uses explicit corner geometry");
        Check(plugin.GetType("ImmersiveGestures.PatternBoard") == null, "No in-play keypad rendering remains");
        Check(runtime.GetField("spellTraces", BindingFlags.NonPublic | BindingFlags.Instance).FieldType.GetElementType().Name == "FixedGridTrace",
            "Gameplay captures a freeform path instead of fixed keypad hits");
        Check(directReferences.Any(m => m.Name == "Match")
            && !directReferences.Any(m => m.DeclaringType.FullName == "ImmersiveGestures.HandSample" && m.Name == "Position"),
            "Gameplay matches normalized shapes without a fixed head-relative drawing region");
        Check(panelTick.Any(m => m.Name == "Match") && !panelTick.Any(m => m.Name == "ToPattern")
            && panelTick.Any(m => m.DeclaringType.FullName == "ImmersiveGestures.SwipeTrail" && m.Name == "Show"),
            "Practice matches the stroke and shows fingertip feedback");
        Check(selector.Any(m => m.Name == "ShowSpellFeedback"), "Successful native spell loading displays feedback");
        var notice = plugin.GetType("ImmersiveGestures.SpellSelectionFeedback", true);
        var showNotice = References(notice.GetMethod("Show", BindingFlags.Instance | BindingFlags.NonPublic)).ToArray();
        foreach (string member in new[] { "Spawn", "Play", "SetIntensity", "get_unscaledTime" })
            Check(showNotice.Any(m => m.Name == member), "Selection feedback uses native effects and real-time duration " + member);
        var showFeedback = References(runtime.GetMethod("ShowSpellFeedback", BindingFlags.Instance | BindingFlags.NonPublic)).ToArray();
        Check(showFeedback.Any(m => m.Name == "iconEffectData"), "Feedback uses the spell wheel's catalog icon");
        Check(References(notice.GetMethod("Hide", BindingFlags.Instance | BindingFlags.NonPublic)).Any(m => m.Name == "Despawn"), "Transient icon despawns its own native effect");
        var tkPrefix = References(plugin.GetType("ImmersiveGestures.InputHooks", true).GetMethod("TelekinesisPrefix", BindingFlags.NonPublic | BindingFlags.Static)).ToArray();
        Check(tkPrefix.Any(m => m.Name == "OwnsTelekinesis") && tkPrefix.Any(m => m.Name == "DrivesTelekinesis"), "Hardware release and zero axes cannot overwrite active gesture TK");
        var tickReferences = References(runtime.GetMethod("Tick", BindingFlags.NonPublic | BindingFlags.Instance)).ToArray();
        Check(tickReferences.Any(m => m.Name == "TelekinesisClaims"), "Targeted TK acquisition takes priority over spell and wheel signs");
        var trailGate = plugin.GetType("ImmersiveGestures.SwipeGesture", true).GetMethod("ShowTrail");
        var gateCalls = References(trailGate).ToArray();
        Check(gateCalls.Any(m => m.Name == "get_TrailReady") && gateCalls.Any(m => m.Name == "get_HasHorizontalMotion")
            && tickReferences.Contains(trailGate) && gateCalls.Any(m => m.Name == "get_PointCount")
            && tickReferences.Any(m => m.Name == "get_VerticalCancelled"),
            "Horizontal feedback respects spell segments and vertical cancellation");
        Check(References(runtime.GetMethod("ResetState", BindingFlags.NonPublic | BindingFlags.Instance)).Any(m => m.Name == "ResetTelekinesis"), "Scene and input resets clean up owned TK");
        var patterns = script.GetField("UsePatterns"); var signs = script.GetField("UseSigns");
        Check((bool)patterns.GetValue(null) && (bool)signs.GetValue(null), "Global spell switches default enabled");
        var directEnabled = script.GetMethod("DirectEnabled"); var wheelBlocked = script.GetMethod("WheelInputBlocked");
        for (int bits = 0; bits < 4; bits++)
        {
            patterns.SetValue(null, (bits & 1) != 0); signs.SetValue(null, (bits & 2) != 0);
            foreach (int mode in new[] { 0, 1, 2, 3, 4 })
            {
                bool expectedDirect = mode == 3 ? (bits & 1) != 0 : mode == 4 && (bits & 2) != 0;
                Check((bool)directEnabled.Invoke(null, new object[] { mode }) == expectedDirect, "Independent global switches mode " + mode);
                Check((bool)wheelBlocked.Invoke(null, new object[] { mode, true }) == expectedDirect, "Disabled direct selection restores native wheel input");
                Check(!(bool)wheelBlocked.Invoke(null, new object[] { mode, false }), "Enabled native input remains available");
            }
        }
        patterns.SetValue(null, true); signs.SetValue(null, true);
        Array signChoices = (Array)script.GetMethod("SignValues").Invoke(null, null);
        Check(signChoices.Length == 33, "All 32 TK finger combinations plus disabled");
        foreach (string field in new[] { "TKGrab", "TKSpin", "TKPull", "TKRepel" })
            Check((int)script.GetField(field).GetValue(null) == -1, "TK stays unassigned until JSON defaults load: " + field);
        var optionMembers = script.GetMembers(BindingFlags.Public | BindingFlags.Static)
            .Where(m => m.GetCustomAttributesData().Any(a => a.AttributeType.Name == "ModOption")).ToArray();
        var saveKeys = optionMembers.Select(m => (string)m.GetCustomAttributesData().Single(a => a.AttributeType.Name == "ModOption")
            .NamedArguments.Single(a => a.MemberName == "name").TypedValue.Value).ToArray();
        Check(saveKeys.Length == 18 && saveKeys.Distinct().Count() == saveKeys.Length, "ModOption save keys are unique across categories");
        // Exercise the actual game's managed option store without constructing
        // a scene or calling its disk-save methods.
        Type optionsType = game.GetType("ThunderRoad.Options", true);
        object isolatedOptions = RuntimeHelpers.GetUninitializedObject(optionsType);
        FieldInfo savedOptions = optionsType.GetField("modOptions");
        savedOptions.SetValue(isolatedOptions, Activator.CreateInstance(savedOptions.FieldType));
        MethodInfo setOption = optionsType.GetMethod("SetModOption"), getOption = optionsType.GetMethod("TryGetModOptionParameter");
        string[] wheelKeys = { "Left spell selection", "Right spell selection" };
        for (int i = 0; i < wheelKeys.Length; i++) setOption.Invoke(isolatedOptions, new object[] { "GestureTest", wheelKeys[i], 1 + i, true });
        for (int i = 0; i < wheelKeys.Length; i++)
        {
            object[] query = { "GestureTest", wheelKeys[i], 0, true };
            Check((bool)getOption.Invoke(isolatedOptions, query) && (int)query[2] == 1 + i, "Native option store keeps " + wheelKeys[i] + " independent");
        }
        var resultUi = References(panel.GetMethod("ShowRecognition", BindingFlags.NonPublic | BindingFlags.Instance)).ToArray();
        var feedbackUi = References(panel.GetMethod("ShowStatus", BindingFlags.NonPublic | BindingFlags.Instance)).ToArray();
        Check(feedbackUi.Any(m => m.Name == "status") && !panelOpen.Any(m => m.Name == "feedback"), "Recognition uses the shared footer");
        Check(resultUi.Any(m => m.Name == "ShowStatus") && !resultUi.Any(m => m.Name == "draft" || m.Name == "selected" || m.Name == "Save"), "Live results preserve selection and edits");
        var matchesSaved = panel.GetMethod("MatchesSaved", BindingFlags.NonPublic | BindingFlags.Static);
        var ruleType = matchesSaved.GetParameters()[0].ParameterType;
        var baselineRule = Activator.CreateInstance(ruleType);
        var draftRule = Activator.CreateInstance(ruleType);
        bool CleanRule() => (bool)matchesSaved.Invoke(null, new[] { draftRule, baselineRule });
        Check(CleanRule(), "Unmodified settings allow confirmation");
        foreach (string field in new[] { "Pattern", "Sign", "ExtendedSign" })
        {
            var member = ruleType.GetField(field);
            member.SetValue(draftRule, field == "Pattern" ? (object)"123" : 1);
            Check(!CleanRule(), field + " changes block confirmation");
            member.SetValue(draftRule, member.GetValue(baselineRule));
            Check(CleanRule(), field + " restored allows confirmation");
        }
        var lockRefs = References(panel.GetMethod("RefreshMode", BindingFlags.NonPublic | BindingFlags.Instance)).ToArray();
        var hints = References(panel.GetMethod("ShowHint", BindingFlags.NonPublic | BindingFlags.Instance)).ToArray();
        Check(hints.Any(m => m.Name == "ShowStatus") && !lockRefs.Any(m => m.Name == "checkHint")
            && !feedbackUi.Any(m => m.Name == "noticeUntil"), "Check hint and results replace each other immediately");
        Check(lockRefs.Any(m => m.Name == "checking") && lockRefs.Any(m => m.Name == "set_interactable")
            && panelTick.Any(m => m.Name == "checking"), "Confirmation locks editing and gates recognition");
        Check(!lockRefs.Any(m => m.Name == "rows") && resultUi.Any(m => m.Name == "practiceMatches")
            && rowReferences.Any(m => m.Name == "practiceMatches"), "Browse rows during checks and highlight recognized actions");
        foreach (string action in new[] { "Visit", "Clear", "Save", "ToggleHand" })
            Check(References(panel.GetMethod(action, BindingFlags.NonPublic | BindingFlags.Instance)).Any(m => m.Name == "checking"), action + " respects confirmation lock");
        Check(script.GetMethod("PracticeSpells") == null && script.GetMethod("PracticeTelekinesis") == null, "No separate practice launchers");
        foreach (string action in new[] { "ConfigureSpells", "ConfigureTelekinesis" })
        {
            MethodInfo launch = script.GetMethod(action);
            Check(launch != null && launch.GetParameters().Length == 1 && launch.GetParameters()[0].ParameterType == typeof(int), action + " launcher signature");
            var attributes = launch.GetCustomAttributesData();
            foreach (string required in new[] { "ModOption", "ModOptionCategory", "ModOptionTooltip", "ModOptionButton", "ModOptionApplyOnPress", "ModOptionDontSave" })
                Check(attributes.Any(a => a.AttributeType.Name == required), action + " " + required);
        }
        Array openValues = (Array)script.GetMethod("OpenValues").Invoke(null, null);
        Check(openValues.Length == 1, "Launch button has a single repeatable action");
        Array modes = (Array)script.GetMethod("WheelValues").Invoke(null, null);
        Check(modes.Length == 3, "Both direct selection modes are available");
        int[] expectedModes = { 0, 3, 4 };
        for (int i = 0; i < modes.Length; i++) Check((int)modes.GetValue(i).GetType().GetField("intValue").GetValue(modes.GetValue(i)) == expectedModes[i], "Removed wheel poses are absent");
        var selectionIndex = script.GetMethod("SelectionIndex", BindingFlags.NonPublic | BindingFlags.Static);
        foreach (int oldMode in new[] { 0, 1, 2, 3, 4, 5 }) Check((int)selectionIndex.Invoke(null, new object[] { oldMode }) == (oldMode == 3 ? 1 : oldMode == 4 ? 2 : 0), "Legacy spell mode migration " + oldMode);
        Check(runtime.GetMethod("UpdateWheel", BindingFlags.NonPublic | BindingFlags.Instance) == null, "No gesture-driven wheel opening remains");
        Check(script.BaseType.FullName == "ThunderRoad.ThunderScript", "Mod entry point");
        var fields = script.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.GetCustomAttributesData().Any(a => a.AttributeType.Name == "ModOption")).ToArray();
        foreach (var field in fields)
        {
            var category = field.GetCustomAttributesData().Single(a => a.AttributeType.Name == "ModOptionCategory").ConstructorArguments;
            string title = (string)category[0].Value;
            int expectedOrder = title == "Menu book" ? 0 : title == "Spell selection" ? 2 : title == "Spell gestures" ? 5 : 10;
            Check(Convert.ToInt32(category[1].Value) == expectedOrder, field.Name + " category order");
        }
        Check(fields.Length == 16, "Gesture and ported menu option fields");
        foreach (string field in new[] { "TKGrab", "TKSpin", "TKPull", "TKRepel", "BlockTKGrab", "BlockTKSpin", "BlockTKPull", "BlockTKRepel" })
            Check(!script.GetField(field).GetCustomAttributesData().Any(a => a.AttributeType.Name == "ModOption"), "No numeric sign selector for " + field);
        var tkOptions = optionMembers.Where(m => m.Name == "ConfigureTelekinesis" || m.Name == "PracticeTelekinesis").ToArray();
        Check(tkOptions.Length == 1 && tkOptions.All(m => m.GetCustomAttributesData().Single(a => a.AttributeType.Name == "ModOptionCategory")
            .ConstructorArguments.Any(a => Equals(a.Value, "ImmersiveGesturesOptCat.SpellGestures"))), "TK exposes a single launcher");
        var tkInitializer = References(runtime.GetMethod("InitializeTelekinesisBindings", BindingFlags.NonPublic | BindingFlags.Instance)).ToArray();
        Check(tkInitializer.Any(m => m.Name == "ImportTelekinesis"), "Dedicated editor imports old sign assignments");
        var panelSave = References(panel.GetMethod("Save", BindingFlags.NonPublic | BindingFlags.Instance)).ToArray();
        Check(panelSave.Any(m => m.Name == "ApplyTelekinesisBindings"), "Saved sign assignments reach live TK runtime");
        Check(panelSave.Any(m => m.Name == "get_CurrentMethodApplied"), "Save feedback distinguishes stored bindings from active hand methods");
        Check(panel.GetMethod("Activate", BindingFlags.NonPublic | BindingFlags.Instance) == null
            && !panelSave.Any(m => m.Name == "SetModOption"), "Saving bindings leaves hand methods alone");
        Check(directReferences.Any(m => m.Name == "ResolveDeferredBook"), "Shape completion resolves overlapping book opening only after spell matching");
        Check(tickReferences.Any(m => m.Name == "Filter") && tickReferences.Any(m => m.Name == "SpellPatternContext"), "Freeform spell strokes are not interrupted by their horizontal book-swipe segment");
        foreach (FieldInfo field in fields)
        {
            var attributes = field.GetCustomAttributesData();
            Check(attributes.Any(a => a.AttributeType.Name == "ModOptionCategory"), field.Name + " category");
            Check(attributes.Any(a => a.AttributeType.Name == "ModOptionTooltip" && a.ConstructorArguments.Count == 2), field.Name + " localized tooltip");
            var option = attributes.Single(a => a.AttributeType.Name == "ModOption");
            Check(option.NamedArguments.Any(a => a.MemberName == "nameLocalizationId"), field.Name + " localized name");
            var sources = option.NamedArguments.Where(a => a.MemberName == "valueSourceName").ToArray();
            if (field.Name.StartsWith("Block", StringComparison.Ordinal))
                Check(sources.Length == 1 && (string)sources[0].TypedValue.Value == "NormalInputValues", field.Name + " uses normal-input enabled/disabled labels");
            if (sources.Length > 0)
            {
                Array values = (Array)script.GetMethod((string)sources[0].TypedValue.Value).Invoke(null, null);
                int index = (int)option.NamedArguments.Single(a => a.MemberName == "defaultValueIndex").TypedValue.Value;
                Check(index >= 0 && index < values.Length, field.Name + " default index");
                foreach (object value in values)
                    if (field.Name == "MenuAnchorOffset")
                        Check(value.GetType().BaseType.GetField("title")?.GetValue(value) is string title && title.EndsWith(" cm", StringComparison.Ordinal),
                            "Numeric centimetre offset title");
                    else Check(value.GetType().BaseType.GetField("titleLocalizationId")?.GetValue(value) is string,
                        field.Name + " localized choice");
            }
        }
        Console.WriteLine("PASS " + passed + " game API and ModOption contract checks.");
    }
}
