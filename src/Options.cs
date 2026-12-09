using ThunderRoad;

namespace ImmersiveGestures
{
    public partial class GestureScript
    {
        [ModOptionCategory("Left spell wheel", 0, "ImmersiveGesturesOptCat.LeftWheel")]
        [ModOption(name = "Left wheel gesture", nameLocalizationId = "ImmersiveGesturesOpt.Method", valueSourceName = nameof(WheelValues), defaultValueIndex = 1, order = 0)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Wheel_desc")]
        public static int LeftWheel = 1;

        [ModOptionCategory("Left spell wheel", 0, "ImmersiveGesturesOptCat.LeftWheel")]
        [ModOption(name = "Left wheel normal input", nameLocalizationId = "ImmersiveGesturesOpt.Block", valueSourceName = nameof(NormalInputValues), defaultValueIndex = 0, order = 1)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Block_desc")]
        public static bool BlockLeftWheel;

        [ModOptionCategory("Right spell wheel", 1, "ImmersiveGesturesOptCat.RightWheel")]
        [ModOption(name = "Right wheel gesture", nameLocalizationId = "ImmersiveGesturesOpt.Method", valueSourceName = nameof(WheelValues), defaultValueIndex = 1, order = 0)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Wheel_desc")]
        public static int RightWheel = 1;

        [ModOptionCategory("Right spell wheel", 1, "ImmersiveGesturesOptCat.RightWheel")]
        [ModOption(name = "Right wheel normal input", nameLocalizationId = "ImmersiveGesturesOpt.Block", valueSourceName = nameof(NormalInputValues), defaultValueIndex = 0, order = 1)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Block_desc")]
        public static bool BlockRightWheel;

        [ModOptionCategory("Menu book", 2, "ImmersiveGesturesOptCat.Book")]
        [ModOption(name = "Book gesture", nameLocalizationId = "ImmersiveGesturesOpt.Method", valueSourceName = nameof(BookValues), defaultValueIndex = 1, order = 0)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Book_desc")]
        public static int Book = 1;

        [ModOptionCategory("Menu book", 2, "ImmersiveGesturesOptCat.Book")]
        [ModOption(name = "Book normal input", nameLocalizationId = "ImmersiveGesturesOpt.Block", valueSourceName = nameof(NormalInputValues), defaultValueIndex = 0, order = 1)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Block_desc")]
        public static bool BlockBook;

        [ModOptionCategory("UI confirmation", 3, "ImmersiveGesturesOptCat.Confirm")]
        [ModOption(name = "UI confirmation gesture", nameLocalizationId = "ImmersiveGesturesOpt.Method", valueSourceName = nameof(ConfirmValues), defaultValueIndex = 1, order = 0)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Confirm_desc")]
        public static int Confirm = 1;

        [ModOptionCategory("UI confirmation", 3, "ImmersiveGesturesOptCat.Confirm")]
        [ModOption(name = "UI confirmation normal input", nameLocalizationId = "ImmersiveGesturesOpt.Block", valueSourceName = nameof(NormalInputValues), defaultValueIndex = 0, order = 1)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Block_desc")]
        public static bool BlockConfirm;

        [ModOptionCategory("UI scrolling", 4, "ImmersiveGesturesOptCat.Scroll")]
        [ModOption(name = "UI scroll gesture", nameLocalizationId = "ImmersiveGesturesOpt.Method", valueSourceName = nameof(ScrollValues), defaultValueIndex = 1, order = 0)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Scroll_desc")]
        public static int Scroll = 1;

        [ModOptionCategory("UI scrolling", 4, "ImmersiveGesturesOptCat.Scroll")]
        [ModOption(name = "UI scroll normal input", nameLocalizationId = "ImmersiveGesturesOpt.Block", valueSourceName = nameof(NormalInputValues), defaultValueIndex = 0, order = 1)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Block_desc")]
        public static bool BlockScroll;

        [ModOptionCategory("Advanced", 10, "ImmersiveGesturesOptCat.Advanced")]
        [ModOption(name = "Debug log", nameLocalizationId = "ImmersiveGesturesOpt.Debug", defaultValueIndex = 0, order = 0)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Debug_desc")]
        public static bool DebugLog;

        [ModOptionCategory("Spell gestures", 5, "ImmersiveGesturesOptCat.SpellGestures")]
        [ModOption(name = "Use individual gestures", nameLocalizationId = "ImmersiveGesturesOpt.UsePatterns", valueSourceName = nameof(EnabledValues), defaultValueIndex = 1, order = 0)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.UsePatterns_desc")]
        public static bool UsePatterns = true;

        [ModOptionCategory("Spell gestures", 5, "ImmersiveGesturesOptCat.SpellGestures")]
        [ModOption(name = "Use individual hand signs", nameLocalizationId = "ImmersiveGesturesOpt.UseSigns", valueSourceName = nameof(EnabledValues), defaultValueIndex = 1, order = 1)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.UseSigns_desc")]
        public static bool UseSigns = true;

        public static int TKGrab = 0;

        public static bool BlockTKGrab;

        public static int TKSpin = 22;

        public static bool BlockTKSpin;

        public static int TKPull = 15;

        public static bool BlockTKPull;

        public static int TKRepel = 23;

        public static bool BlockTKRepel;

        [ModOptionCategory("Spell gestures", 5, "ImmersiveGesturesOptCat.SpellGestures")]
        [ModOption(name = "Configure", nameLocalizationId = "ImmersiveGesturesOpt.Setup", valueSourceName = nameof(OpenValues), defaultValueIndex = 0, order = 2)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Setup_desc")]
        [ModOptionButton, ModOptionApplyOnPress, ModOptionDontSave]
        public static void ConfigureSpells(int value) { if (Running && Runtime) Runtime.OpenSpellPanel(false); }

        [ModOptionCategory("Spell gestures", 5, "ImmersiveGesturesOptCat.SpellGestures")]
        [ModOption(name = "Practice", nameLocalizationId = "ImmersiveGesturesOpt.Practice", valueSourceName = nameof(OpenValues), defaultValueIndex = 0, order = 3)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Practice_desc")]
        [ModOptionButton, ModOptionApplyOnPress, ModOptionDontSave]
        public static void PracticeSpells(int value) { if (Running && Runtime) Runtime.OpenSpellPanel(true); }

        [ModOptionCategory("Telekinesis signs", 6, "ImmersiveGesturesOptCat.Telekinesis")]
        [ModOption(name = "Configure telekinesis", nameLocalizationId = "ImmersiveGesturesOpt.Setup", valueSourceName = nameof(OpenValues), defaultValueIndex = 0, order = 0)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.TKSetup_desc")]
        [ModOptionButton, ModOptionApplyOnPress, ModOptionDontSave]
        public static void ConfigureTelekinesis(int value) { if (Running && Runtime) Runtime.OpenSpellPanel(false, true); }

        [ModOptionCategory("Telekinesis signs", 6, "ImmersiveGesturesOptCat.Telekinesis")]
        [ModOption(name = "Practice telekinesis", nameLocalizationId = "ImmersiveGesturesOpt.Practice", valueSourceName = nameof(OpenValues), defaultValueIndex = 0, order = 1)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.TKPractice_desc")]
        [ModOptionButton, ModOptionApplyOnPress, ModOptionDontSave]
        public static void PracticeTelekinesis(int value) { if (Running && Runtime) Runtime.OpenSpellPanel(true, true); }

        public static ModOptionInt[] OpenValues() => new[] { Choice("Open", 0) };
        public static bool DirectEnabled(int mode) => mode == 3 ? UsePatterns : mode == 4 && UseSigns;
        public static bool DirectInputAllowed(int mode, bool supported, bool disabled) => mode == 3 || (mode == 4 && supported && !disabled);
        public static bool WheelInputBlocked(int mode, bool block) => block && (mode == 1 || mode == 2 || DirectEnabled(mode));
        public static ModOptionBool[] EnabledValues() => new[]
        {
            new ModOptionBool("Disabled", "ImmersiveGesturesOpt.Disabled", false),
            new ModOptionBool("Enabled", "ImmersiveGesturesOpt.Enabled", true)
        };
        public static ModOptionInt[] SignValues()
        {
            var values = new ModOptionInt[33];
            values[0] = Choice("Disabled", -1);
            for (int i = 0; i < 32; i++) values[i + 1] = new ModOptionInt(SpellBindings.SignText(i), "ImmersiveGesturesOpt.Sign" + i, i);
            return values;
        }
        public static ModOptionInt[] WheelValues() => new[] { Choice("Disabled", 0), Choice("PalmForward", 1), Choice("PointUp", 2), Choice("Pattern", 3), Choice("HandSign", 4) };
        public static ModOptionInt[] BookValues() => new[] { Choice("Disabled", 0), Choice("OpenBook", 1), Choice("Swipe", 2) };
        public static ModOptionInt[] ConfirmValues() => new[] { Choice("Disabled", 0), Choice("RightThumb", 1) };
        public static ModOptionInt[] ScrollValues() => new[] { Choice("Disabled", 0), Choice("LeftThumb", 1) };
        // Keep existing bool fields and false/true mapping so saved settings retain their meaning.
        public static ModOptionBool[] NormalInputValues() => new[]
        {
            new ModOptionBool("Enabled", "ImmersiveGesturesOpt.Enabled", false),
            new ModOptionBool("Disabled", "ImmersiveGesturesOpt.Disabled", true)
        };
        private static ModOptionInt Choice(string id, int value) => new ModOptionInt(id, "ImmersiveGesturesOpt." + id, value);
    }
}
