using MLNLab.Tasks;
using UnityEngine;

[AddComponentMenu("Profiles/Cosine Profile (arc-length)")]
public class CosineProfileShape : ProfileShape
{
    [Header("Cosine Profile Parameters")]
    [Tooltip("Width scaling factor")]
    [Min(0f)] public float W = 0.3f;

    [Tooltip("Height scaling factor")]
    [Min(0f)] public float H = 0.05f;

    [Tooltip("Number of π radians to extend on each side")]
    [Min(0f)] public float n = 0.5f;

    [Tooltip("Length of linear extension after cosine curve")]
    [Min(0f)] public float L = 0.1f;

    // Derived constants
    private float a => W / (n * Mathf.PI);
    private float b => H / 2f;
    private float cFactor => Mathf.Sqrt(a * a + (b * b) / 2f);

    // Full arc‐length of cosine from –nπ → +nπ
    private float CosineFullLength => 2f * GetCosineArcLength(n * Mathf.PI);
    // Half‐side: from 0 → +nπ
    private float CosineHalfLength => CosineFullLength / 2f;

    public override float qMax => CosineHalfLength + L;

    /// <summary>
    /// Analytical approximation of ∫₀ᵗ √(a² + b² cos²u) du
    /// </summary>
    private float GetCosineArcLength(float t)
    {
        float c = cFactor;
        // binomial‐series approx gives: c⋅t + (b²/(4c))⋅sin(2t)
        return c * t + ((b * b) / (4f * c)) * Mathf.Sin(2f * t);
    }

    /// <summary>
    /// Slope (dy/dx) of the cosine at t = ±nπ
    /// </summary>
    private float GetEndSlope()
    {
        // dx/dt = a, dy/dt = b ⋅ sin(nπ)
        float dy_dt = b * Mathf.Sin(n * Mathf.PI);
        if (Mathf.Abs(dy_dt) < 1e-6f) return 0f;
        float endSlope = dy_dt / a;
        //Debug.Log(endSlope);
        return endSlope;
    }

    public override Vector2 GetXY(float q)
    {
        float qAbs = Mathf.Abs(q);
        float sign = Mathf.Sign(q);

        if (qAbs <= CosineHalfLength)
        {
            // --- Cosine portion: invert arc‐length → t
            float t = qAbs / cFactor;
            if (sign < 0) t = -t;  // takes care of direction

            // Newton–Raphson refine (3 iters)
            for (int i = 0; i < 3; i++)
            {
                float arc    = GetCosineArcLength(Mathf.Abs(t)) * Mathf.Sign(t);
                float prime  = Mathf.Sqrt(a*a + (b*b)/2f + (b*b)/2f * Mathf.Cos(2f * t));
                t -= (arc - q) / prime; 
            }

            float x = a * t;
            float y = b * (1f - Mathf.Cos(t));
            return new Vector2(x, y);
        }
        else
        {
            // --- Linear extension beyond cosine
            float extraQ = qAbs - CosineHalfLength;
            float slope  = GetEndSlope();
            float dirNorm = Mathf.Sqrt(1f + slope * slope);
            float dx = extraQ / dirNorm;
            float dy = slope * dx;

            // endpoint of cosine at +nπ
            float xEnd = a * n * Mathf.PI;
            float yEnd = b * (1f - Mathf.Cos(n * Mathf.PI));

            return new Vector2(sign * (xEnd + dx), yEnd + dy);
        }
    }

    public override float GetSlope(float q)
    {
        float qAbs = Mathf.Abs(q);
        float sign = Mathf.Sign(q);

        if (qAbs <= CosineHalfLength)
        {
            // Find t same way as in GetXY
            float t = qAbs / cFactor;
            if (sign < 0) t = -t; // takes care of direction

            for (int i = 0; i < 3; i++)
            {
                float arc   = GetCosineArcLength(Mathf.Abs(t)) * Mathf.Sign(t);
                float prime = Mathf.Sqrt(a*a + (b*b)/2f + (b*b)/2f * Mathf.Cos(2f * t));
                t -= (arc - q) / prime;
            }

            // slope = (dy/dt)/(dx/dt) = (b·sin t) / a
            float slopeVal = (b * Mathf.Sin(t)) / a;
            return slopeVal;
        }
        else
        {
            return sign * GetEndSlope();
        }
    }

    public override float GetQFromX(float x)
    {
        float sign = Mathf.Sign(x);
        float xAbs = Mathf.Abs(x);
        float q = Mathf.Clamp(xAbs, 0f, qMax);

        // Newtown‐style on GetXY(q).x = x
        for (int i = 0; i < 6; i++)
        {
            Vector2 xy = GetXY(q);
            float dx = xy.x - xAbs;
            if (Mathf.Abs(dx) < 1e-5f) break;

            float slope = GetSlope(q);
            float invLen = 1f / Mathf.Sqrt(1f + slope * slope);
            q -= dx * invLen;
            q = Mathf.Clamp(q, 0f, qMax);
        }

        return sign * q;
    }
}
