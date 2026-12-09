using ThunderRoad;

namespace ImmersiveGestures
{
    public sealed partial class GestureRuntime
    {
        private readonly SpellBookArbitration spellBookArbitration = new SpellBookArbitration();
        private bool SpellPatternContext(Side side)
        {
            int mode = side == Side.Left ? GestureScript.LeftWheel : GestureScript.RightWheel;
            Pointer pointer = Pointer.GetPointer(side); WheelMenuSpell wheel = WheelMenuSpell.GetSide(side);
            return CanRun && mode == 3 && GestureScript.UsePatterns && !SpellPanelOpen && !book.Preview && !MenubookTouch.Active
                && !SpellSelectionBlocked(side) && !TelekinesisClaims(side) && !(pointer && pointer.isPointingUI)
                && !(wheel && wheel.selectorActive) && !(UIPlayerMenu.instance && UIPlayerMenu.instance.IsShownToPlayer)
                && PatternPointing(Sample(side, true), side);
        }
        private void ResolveDeferredBook(Side side, bool spellMatched)
        {
            if (spellBookArbitration.Complete(side == Side.Right, spellMatched) != BookAction.Open) return;
            if (CanRun && GestureScript.Book == 2 && UIPlayerMenu.instance && !UIPlayerMenu.instance.IsPinned
                && !UIPlayerMenu.instance.IsShownToPlayer && !SpellPanelOpen && !SpellSelectionBlocked(side))
                PlayerControl.local.ToggleMenu(true, false);
        }
    }
}
