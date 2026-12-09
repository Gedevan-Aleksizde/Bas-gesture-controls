namespace ImmersiveGestures
{
    // A freeform spell can contain the same horizontal segment as book opening.
    // Wait for the completed shape before deciding which action owns that stroke.
    public sealed class SpellBookArbitration
    {
        private bool pending, rightHand;
        public BookAction Filter(BookAction action, bool spellDrawing, bool right)
        {
            if (action != BookAction.Open || !spellDrawing) return action;
            pending = true; rightHand = right; return BookAction.None;
        }
        public BookAction Complete(bool right, bool spellMatched)
        {
            if (!pending || right != rightHand) return BookAction.None;
            pending = false; return spellMatched ? BookAction.None : BookAction.Open;
        }
        public void Cancel(bool right) { if (right == rightHand) pending = false; }
        public void Reset() { pending = false; }
    }
}
