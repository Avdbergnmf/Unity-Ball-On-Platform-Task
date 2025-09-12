using MLNLab.Tasks;
using UnityEngine;

[AddComponentMenu("Profiles/Flat-Ramp Profile (arc-length)")]
public class FlatRampProfileShape : ProfileShape
{
    [Header("Flat-Ramp Parameters")]
    [Tooltip("Half-width of the flat bottom")]
    [Min(0f)] public float W = 0.15f;

    [Tooltip("Length of the ramp measured along its slope")]
    [Min(0f)] public float L = 0.1f;

    [Tooltip("Transition length to smoothen transition to ramp. Starts after W, and cuts into length L. To get smooth transition of ball, this should be > radiusBall * phiRad")]
    [Min(0f)] public float T = 0.05f;                  // transition length ≤ L

    [Tooltip("Ramp angle from horizontal in degrees")]
    [Range(0f, 90f)] public float phiDeg = 15f;

    float phiRad => phiDeg * Mathf.Deg2Rad;

    float R_t => (T > 0f ? T / phiRad : 0f);

    private void OnValidate()
    {
        W = Mathf.Max(0f, W);
        L = Mathf.Max(0f, L);
        T = Mathf.Clamp(T, 0f, L);
        phiDeg = Mathf.Clamp(phiDeg, 0f, 90f);

        float ballR = 0.05f;
        float minimumT = ballR * phiRad;
        if (minimumT > T)
        {
            Debug.Log(
              $"T is too small for ball radius {ballR:F2} m to ensure a continuous transition. " +
              $"Minimum T should be at least {minimumT:F3} m."
            );
        }
    }

    /// <summary>
    /// Total arc-length half-span = flat + ramp
    /// </summary>
    public override float qMax => W + L;

    /// <summary>
    /// Map signed arc-length q -> world-space (x,y).
    /// </summary>
    public override Vector2 GetXY(float q)
    {
        float qAbs = Mathf.Abs(q);
        float sign = Mathf.Sign(q);

        // 1) flat
        if (qAbs <= W)
            return new Vector2(q, 0f);

        // 2) transition arc
        if (qAbs <= W + T)
        {
            float s = qAbs - W;                  // 0->T
            float phi = s / R_t;                   // 0->phi
            float x_off = R_t * Mathf.Sin(phi);
            float y_ = R_t * (1f - Mathf.Cos(phi));
            return new Vector2(sign * (W + x_off), y_);
        }

        // 3) pure ramp beyond transition
        float s2 = qAbs - (W + T);                   // extra beyond T
        // end‐of‐transition point:
        float x_t = R_t * Mathf.Sin(phiRad);
        float y_t = R_t * (1f - Mathf.Cos(phiRad));
        // now advance along slope φ
        float x = W + x_t + s2 * Mathf.Cos(phiRad);
        float y = y_t + s2 * Mathf.Sin(phiRad);
        return new Vector2(sign * x, y);
    }

    /// <summary>
    /// dy/dx at q.
    /// </summary>
    public override float GetSlope(float q)
    {
        float qAbs = Mathf.Abs(q);
        float sign = Mathf.Sign(q);

        if (qAbs <= W)
            return 0f;

        if (qAbs <= W + T)
        {
            float s = qAbs - W;
            float phi = s / R_t;
            return sign * Mathf.Tan(phi);
        }

        return sign * Mathf.Tan(phiRad);
    }

    /// <summary>
    /// Invert x→q by Newton–Raphson on GetXY(q).x = x. Doesn't need to be super precise, just using this for the dropping animation.
    /// </summary>
    public override float GetQFromX(float x)
    {
        float sgn = Mathf.Sign(x);
        float xAbs = Mathf.Abs(x);
        float q = Mathf.Clamp(xAbs, 0f, qMax);  // initial guess

        // refine:
        for (int i = 0; i < 6; i++)
        {
            Vector2 xy = GetXY(q);
            float dx = xy.x - xAbs;
            if (Mathf.Abs(dx) < 1e-5f) break;

            // derivative dx/dq = cos(local φ(q))
            float slope = GetSlope(q);
            float inv = 1f / Mathf.Sqrt(1f + slope * slope);
            q -= dx * inv;
            q = Mathf.Clamp(q, 0f, qMax);
        }
        return sgn * q;

        // Old version (>W), below W: q=x
        //float s = (absX - W) / Mathf.Cos(phiRad);             // invert x = W + s*cos(phi)  =>  s = (absX - W)/cos(phi)
        //s = Mathf.Clamp(s, 0f, L);
        //return sign * (W + s);
    }
}
