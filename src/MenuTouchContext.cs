using UnityEngine;

namespace ImmersiveGestures
{
    internal static class MenuTouchContext
    {
        internal static Transform InputRoot => GestureScript.Runtime ? GestureScript.Runtime.SpellTouchRoot : null;
        internal static void Enable() { MenuPortCompatibility.Enable(); DirectTouchSurfaces.StartTracking(); }
        internal static void Disable()
        {
            try
            {
                MenubookTouch.Shutdown();
                TouchRipple.Clear(); TouchContactPoint.Clear();
                DirectTouchSurfaces.StopTracking();
                HandPanelConstraint.Reset();
                foreach (var pose in Resources.FindObjectsOfTypeAll<MenubookPose>()) Object.Destroy(pose);
            }
            finally { MenuPortCompatibility.Disable(); }
        }
    }
}
