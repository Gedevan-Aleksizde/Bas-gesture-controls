using ThunderRoad;

namespace ImmersiveGestures
{
    public partial class GestureScript
    {
        [ModOptionCategory("Spell selection", 0, "ImmersiveGesturesOptCat.SpellSelection")]
        [ModOption(name = "Left spell selection", nameLocalizationId = "ImmersiveGesturesOpt.LeftMethod", valueSourceName = nameof(WheelValues), defaultValueIndex = 0, order = 0)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Wheel_desc")]
        public static int LeftWheel = 0;

        [ModOptionCategory("Spell selection", 0, "ImmersiveGesturesOptCat.SpellSelection")]
        [ModOption(name = "Left wheel normal input", nameLocalizationId = "ImmersiveGesturesOpt.LeftNormal", valueSourceName = nameof(NormalInputValues), defaultValueIndex = 0, order = 1)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Block_desc")]
        public static bool BlockLeftWheel;

        [ModOptionCategory("Spell selection", 0, "ImmersiveGesturesOptCat.SpellSelection")]
        [ModOption(name = "Right spell selection", nameLocalizationId = "ImmersiveGesturesOpt.RightMethod", valueSourceName = nameof(WheelValues), defaultValueIndex = 0, order = 2)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Wheel_desc")]
        public static int RightWheel = 0;

        [ModOptionCategory("Spell selection", 0, "ImmersiveGesturesOptCat.SpellSelection")]
        [ModOption(name = "Right wheel normal input", nameLocalizationId = "ImmersiveGesturesOpt.RightNormal", valueSourceName = nameof(NormalInputValues), defaultValueIndex = 0, order = 3)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Block_desc")]
        public static bool BlockRightWheel;

        [ModOptionCategory("Menu book", 2, "ImmersiveGesturesOptCat.Book")]
        [ModOption(name = "Menu normal enabled", nameLocalizationId = "ImmersiveGesturesOpt.BookNormal", valueSourceName = nameof(EnabledValues), defaultValueIndex = 1, order = 0)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.BookNormal_desc")]
        public static bool BookNormal = true;
        [ModOptionCategory("Menu book", 2, "ImmersiveGesturesOptCat.Book")]
        [ModOption(name = "Menu swipe enabled", nameLocalizationId = "ImmersiveGesturesOpt.BookSwipe", valueSourceName = nameof(EnabledValues), defaultValueIndex = 1, order = 1)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.BookSwipe_desc")]
        public static bool BookSwipe = true;
        [ModOptionCategory("Menu book", 2, "ImmersiveGesturesOptCat.Book")]
        [ModOption(name = "Menu opening enabled", nameLocalizationId = "ImmersiveGesturesOpt.BookOpen", valueSourceName = nameof(EnabledValues), defaultValueIndex = 1, order = 2)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.BookOpen_desc")]
        public static bool BookOpen = true;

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

        public static int TKGrab = -1;

        public static bool BlockTKGrab;

        public static int TKSpin = -1;

        public static bool BlockTKSpin;

        public static int TKPull = -1;

        public static bool BlockTKPull;

        public static int TKRepel = -1;

        public static bool BlockTKRepel;

        [ModOptionCategory("Spell gestures", 5, "ImmersiveGesturesOptCat.SpellGestures")]
        [ModOption(name = "Configure", nameLocalizationId = "ImmersiveGesturesOpt.SpellSetup", valueSourceName = nameof(OpenValues), defaultValueIndex = 0, order = 2)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Setup_desc")]
        [ModOptionButton, ModOptionApplyOnPress, ModOptionDontSave]
        public static void ConfigureSpells(int value) { if (Running && Runtime) Runtime.OpenSpellPanel(false); }

        [ModOptionCategory("Spell gestures", 5, "ImmersiveGesturesOptCat.SpellGestures")]
        [ModOption(name = "Practice", nameLocalizationId = "ImmersiveGesturesOpt.SpellPractice", valueSourceName = nameof(OpenValues), defaultValueIndex = 0, order = 3)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Practice_desc")]
        [ModOptionButton, ModOptionApplyOnPress, ModOptionDontSave]
        public static void PracticeSpells(int value) { if (Running && Runtime) Runtime.OpenSpellPanel(true); }

        [ModOptionCategory("Spell gestures", 5, "ImmersiveGesturesOptCat.SpellGestures")]
        [ModOption(name = "Configure telekinesis", nameLocalizationId = "ImmersiveGesturesOpt.TKSetup", valueSourceName = nameof(OpenValues), defaultValueIndex = 0, order = 4)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.TKSetup_desc")]
        [ModOptionButton, ModOptionApplyOnPress, ModOptionDontSave]
        public static void ConfigureTelekinesis(int value) { if (Running && Runtime) Runtime.OpenSpellPanel(false, true); }

        [ModOptionCategory("Spell gestures", 5, "ImmersiveGesturesOptCat.SpellGestures")]
        [ModOption(name = "Practice telekinesis", nameLocalizationId = "ImmersiveGesturesOpt.TKPractice", valueSourceName = nameof(OpenValues), defaultValueIndex = 0, order = 5)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.TKPractice_desc")]
        [ModOptionButton, ModOptionApplyOnPress, ModOptionDontSave]
        public static void PracticeTelekinesis(int value) { if (Running && Runtime) Runtime.OpenSpellPanel(true, true); }

        public static ModOptionInt[] OpenValues() => new[] { Choice("Open", 0) };
        public static bool DirectEnabled(int mode) => mode == 3 ? UsePatterns : mode == 4 && UseSigns;
        public static bool DirectInputAllowed(int mode, bool supported, bool disabled) => mode == 3 || (mode == 4 && supported && !disabled);
        public static bool WheelInputBlocked(int mode, bool block) => block && DirectEnabled(mode);
        internal static int SelectionIndex(int mode) => mode == 3 ? 1 : mode == 4 ? 2 : 0;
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
        public static ModOptionInt[] WheelValues() => new[] { Choice("Disabled", 0), Choice("Pattern", 3), Choice("HandSign", 4) };
        public static ModOptionInt[] BookValues() => new[] { Choice("Disabled", 0), Choice("OpenBook", 1), Choice("Swipe", 2) };
        // Keep existing bool fields and false/true mapping so saved settings retain their meaning.
        public static ModOptionBool[] NormalInputValues() => new[]
        {
            new ModOptionBool("Enabled", "ImmersiveGesturesOpt.Enabled", false),
            new ModOptionBool("Disabled", "ImmersiveGesturesOpt.Disabled", true)
        };
        private static ModOptionInt Choice(string id, int value) => new ModOptionInt(id, "ImmersiveGesturesOpt." + id, value);
    }
}
