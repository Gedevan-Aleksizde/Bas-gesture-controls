using ThunderRoad;

namespace ImmersiveGestures
{
    public partial class GestureScript
    {
        [ModOptionCategory("Left spell wheel", 0, "ImmersiveGesturesOptCat.LeftWheel")]
        [ModOption(name = "Gesture", nameLocalizationId = "ImmersiveGesturesOpt.Method", valueSourceName = nameof(WheelValues), defaultValueIndex = 1, order = 0)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Wheel_desc")]
        public static int LeftWheel = 1;

        [ModOptionCategory("Left spell wheel", 0, "ImmersiveGesturesOptCat.LeftWheel")]
        [ModOption(name = "Disable normal input", nameLocalizationId = "ImmersiveGesturesOpt.Block", defaultValueIndex = 0, order = 1)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Block_desc")]
        public static bool BlockLeftWheel;

        [ModOptionCategory("Right spell wheel", 1, "ImmersiveGesturesOptCat.RightWheel")]
        [ModOption(name = "Gesture", nameLocalizationId = "ImmersiveGesturesOpt.Method", valueSourceName = nameof(WheelValues), defaultValueIndex = 1, order = 0)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Wheel_desc")]
        public static int RightWheel = 1;

        [ModOptionCategory("Right spell wheel", 1, "ImmersiveGesturesOptCat.RightWheel")]
        [ModOption(name = "Disable normal input", nameLocalizationId = "ImmersiveGesturesOpt.Block", defaultValueIndex = 0, order = 1)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Block_desc")]
        public static bool BlockRightWheel;

        [ModOptionCategory("Menu book", 2, "ImmersiveGesturesOptCat.Book")]
        [ModOption(name = "Gesture", nameLocalizationId = "ImmersiveGesturesOpt.Method", valueSourceName = nameof(BookValues), defaultValueIndex = 1, order = 0)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Book_desc")]
        public static int Book = 1;

        [ModOptionCategory("Menu book", 2, "ImmersiveGesturesOptCat.Book")]
        [ModOption(name = "Disable normal input", nameLocalizationId = "ImmersiveGesturesOpt.Block", defaultValueIndex = 0, order = 1)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Block_desc")]
        public static bool BlockBook;

        [ModOptionCategory("UI confirmation", 3, "ImmersiveGesturesOptCat.Confirm")]
        [ModOption(name = "Gesture", nameLocalizationId = "ImmersiveGesturesOpt.Method", valueSourceName = nameof(ConfirmValues), defaultValueIndex = 1, order = 0)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Confirm_desc")]
        public static int Confirm = 1;

        [ModOptionCategory("UI confirmation", 3, "ImmersiveGesturesOptCat.Confirm")]
        [ModOption(name = "Disable normal input", nameLocalizationId = "ImmersiveGesturesOpt.Block", defaultValueIndex = 0, order = 1)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Block_desc")]
        public static bool BlockConfirm;

        [ModOptionCategory("UI scrolling", 4, "ImmersiveGesturesOptCat.Scroll")]
        [ModOption(name = "Gesture", nameLocalizationId = "ImmersiveGesturesOpt.Method", valueSourceName = nameof(ScrollValues), defaultValueIndex = 1, order = 0)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Scroll_desc")]
        public static int Scroll = 1;

        [ModOptionCategory("UI scrolling", 4, "ImmersiveGesturesOptCat.Scroll")]
        [ModOption(name = "Disable normal input", nameLocalizationId = "ImmersiveGesturesOpt.Block", defaultValueIndex = 0, order = 1)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.Block_desc")]
        public static bool BlockScroll;

        public static ModOptionInt[] WheelValues() => new[] { Choice("Disabled", 0), Choice("PalmForward", 1), Choice("PointUp", 2) };
        public static ModOptionInt[] BookValues() => new[] { Choice("Disabled", 0), Choice("OpenBook", 1), Choice("Swipe", 2) };
        public static ModOptionInt[] ConfirmValues() => new[] { Choice("Disabled", 0), Choice("RightThumb", 1) };
        public static ModOptionInt[] ScrollValues() => new[] { Choice("Disabled", 0), Choice("LeftThumb", 1) };
        private static ModOptionInt Choice(string id, int value) => new ModOptionInt(id, "ImmersiveGesturesOpt." + id, value);
    }
}
