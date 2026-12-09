using UnityEngine;

namespace ImmersiveGestures
{
    internal static class HandPanelConstraintMath
    {
        internal const float Skin = .002f;
        internal static Vector3 Correction(Vector3 point, Vector3 planePoint, Vector3 outwardNormal, float radius = 0)
        {
            float penetration = radius + Skin - Vector3.Dot(point - planePoint, outwardNormal);
            return penetration > 0 ? outwardNormal * penetration : Vector3.zero;
        }
        internal static Vector3 StopInwardVelocity(Vector3 velocity, Vector3 outwardNormal)
        {
            float inward = Vector3.Dot(velocity, outwardNormal);
            return inward < 0 ? velocity - outwardNormal * inward : velocity;
        }
        internal static bool NearRectangle(Vector3 point, float left, float right, float bottom, float top, float paddingX, float paddingY)
            => Inside(point, left - paddingX, right + paddingX, bottom - paddingY, top + paddingY);
        internal static bool Inside(Vector3 localPoint, float left, float right, float bottom, float top)
            => localPoint.x >= left && localPoint.x <= right && localPoint.y >= bottom && localPoint.y <= top;
    }
}
