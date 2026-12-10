using UnityEngine;

namespace ImmersiveGestures
{
    internal static class MenuTouchContext
    {
        internal static Transform InputRoot => GestureScript.Runtime ? GestureScript.Runtime.SpellTouchRoot : null;
        internal static void Enable() { MenuPortCompatibility.Enable(); DirectTouchSurfaces.StartTracking(); }
        private static void Cleanup(System.Action action)
        { try { action(); } catch (System.Exception error) { Debug.LogError("[ImmersiveGestures] Menu cleanup failed: " + error); } }
        internal static void Disable()
        {
            try
            {
                Cleanup(MenubookTouch.Shutdown);
                Cleanup(TouchRipple.Clear); Cleanup(TouchContactPoint.Clear);
                Cleanup(DirectTouchSurfaces.StopTracking);
                Cleanup(HandPanelConstraint.Reset);
                foreach (var pose in Resources.FindObjectsOfTypeAll<MenubookPose>()) Object.Destroy(pose);
            }
            finally { MenuPortCompatibility.Disable(); }
        }
    }
}
