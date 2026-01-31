
using UnityEngine;

public static class BezierCurve_Projectile
{
    public static Vector3 GetPoint(Vector3 p0, Vector3 p1, Vector3 p2, float t)
    {
        Vector3 first = Vector3.Lerp(p0, p1, t); 
        Vector3 second = Vector3.Lerp(p1, p2, t);
        Vector3 point = Vector3.Lerp(first, second, t);

        return point;

    }
    public static Vector3 GetFirstDerivative(Vector3 p0, Vector3 p1, Vector3 p2, float t)
    {
        t = Mathf.Clamp01(t);
        return 2f * (1f - t) * (p1 - p0) + 2f * t * (p2 - p1);
    }


}