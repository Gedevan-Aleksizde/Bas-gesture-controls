using System.Linq;
using ThunderRoad;

namespace ImmersiveGestures
{
    public partial class GestureScript
    {
        [ModOptionCategory("Menu book", 2, "ImmersiveGesturesOptCat.Book")]
        [ModOption(name = "Menu anchor", nameLocalizationId = "ImmersiveGesturesOpt.MenuAnchor", valueSourceName = nameof(MenuAnchors), defaultValueIndex = 1, order = 2)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.MenuAnchor_desc")]
        public static MenuAnchor MenuAnchorMode = MenuAnchor.Fixed;

        [ModOptionCategory("Menu book", 2, "ImmersiveGesturesOptCat.Book")]
        [ModOption(name = "Menu anchor offset", nameLocalizationId = "ImmersiveGesturesOpt.MenuAnchorOffset", valueSourceName = nameof(MenuAnchorOffsets), defaultValueIndex = 20, order = 3, interactionType = ModOption.InteractionType.Slider)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.MenuAnchorOffset_desc")]
        public static int MenuAnchorOffset;

        [ModOptionCategory("Menu book", 2, "ImmersiveGesturesOptCat.Book")]
        [ModOption(name = "Menu interaction", nameLocalizationId = "ImmersiveGesturesOpt.MenuInteraction", valueSourceName = nameof(MenuInteractions), defaultValueIndex = 1, order = 4)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.MenuInteraction_desc")]
        public static MenuInteraction MenuInput = MenuInteraction.Touch;

        [ModOptionCategory("Menu book", 2, "ImmersiveGesturesOptCat.Book")]
        [ModOption(name = "Touch with both hands", nameLocalizationId = "ImmersiveGesturesOpt.TouchBothHands", valueSourceName = nameof(EnabledValues), defaultValueIndex = 1, order = 5)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.TouchBothHands_desc")]
        public static bool TouchBothHands = true;

        [ModOptionCategory("Menu book", 2, "ImmersiveGesturesOptCat.Book")]
        [ModOption(name = "Menu fast opening", nameLocalizationId = "ImmersiveGesturesOpt.MenuFastOpen", valueSourceName = nameof(EnabledValues), defaultValueIndex = 1, order = 6)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.MenuFastOpen_desc")]
        public static bool MenuFastOpen = true;

        public static ModOptionInt[] MenuAnchors() => new[] {
            new ModOptionInt("Hand", "ImmersiveGesturesOpt.AnchorHand", 0),
            new ModOptionInt("Fixed", "ImmersiveGesturesOpt.AnchorFixed", 1) };
        public static ModOptionInt[] MenuInteractions() => new[] {
            new ModOptionInt("Ray", "ImmersiveGesturesOpt.InputRay", 0),
            new ModOptionInt("Touch", "ImmersiveGesturesOpt.InputTouch", 1) };
        public static ModOptionInt[] MenuAnchorOffsets() => Enumerable.Range(-20, 41)
            .Select(value => new ModOptionInt(value + " cm", value)).ToArray();
    }
}
