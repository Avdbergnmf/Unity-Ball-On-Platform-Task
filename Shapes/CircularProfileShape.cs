using UnityEngine;

namespace MLNLab.Tasks
{
    /// <summary> Circular arc with straight ramps of length <c>rampLength</c>. </summary>
    public class CircularProfileShape : ProfileShape
    {
        [Header("Circle Parameters")]
        [SerializeField] public float radius = 1f;
        [SerializeField, Range(0f, 360f)] public float arcDegrees = 180f;
        [Tooltip("Straight-ramp length added after each rim (m)")]
        [SerializeField, Min(0f)] public float L = 0f;

        /* ---------- helpers ---------- */
        private float ThetaMax => Mathf.Deg2Rad * arcDegrees * 0.5f;
        private float qArc => radius * ThetaMax;          // arc only

        /// <summary>Total arc-length before escape (arc + ramp).</summary>
        public override float qMax => qArc + L;

        private void OnValidate()
        {
            radius = Mathf.Max(0.01f, radius);
            arcDegrees = Mathf.Clamp(arcDegrees, 0.01f, 360f);
            L = Mathf.Max(0f, L);
        }

        /* ---- geometry -------------------------------------------------- */

        private float Phi(float q) =>
            Mathf.Clamp(q / radius, -ThetaMax, +ThetaMax);

        public override Vector2 GetXY(float q)
        {
            float sgn = Mathf.Sign(q);

            if (Mathf.Abs(q) <= qArc)
            {           // circular part
                float phi = Phi(q);
                float x = radius * Mathf.Sin(phi);
                float y = radius * (1f - Mathf.Cos(phi));
                return new Vector2(x, y);
            }
            else
            {                                // ramp part
                float s = Mathf.Abs(q) - qArc;        // along ramp
                float phiR = ThetaMax * sgn;             // rim angle (±)
                float xR = radius * Mathf.Sin(phiR);   // rim coords
                float yR = radius * (1f - Mathf.Cos(phiR));
                float x = xR + sgn * s * Mathf.Cos(phiR);
                float y = yR + sgn * s * Mathf.Sin(phiR);
                return new Vector2(x, y);
            }
        }

        public override float GetSlope(float q)
        {
            if (Mathf.Abs(q) <= qArc)
                return Mathf.Tan(Phi(q));               // circle
            else
                return Mathf.Tan(ThetaMax) * Mathf.Sign(q); // constant ramp
        }

        public override float GetQFromX(float x)
        {
            /* invert x → q  (arc + ramp)
               1. clamp to rim X to avoid NaNs
               2. if |x| ≤ x_rim  → inside circle → asin
               3. else use linear inverse on ramp
            */
            float xRim = radius * Mathf.Sin(ThetaMax);

            if (Mathf.Abs(x) <= xRim)
            {   // still on circle
                float phi = Mathf.Asin(x / radius);
                return radius * phi;
            }
            else
            {   // on ramp
                float sgn = Mathf.Sign(x);
                float phiR = ThetaMax * sgn;
                float xR = xRim * sgn;                 // rim x (±)
                float s = (x - xR) / Mathf.Cos(phiR); // along ramp
                s = Mathf.Clamp(s, 0f, L);
                return sgn * (qArc + s);
            }
        }
    }
}
