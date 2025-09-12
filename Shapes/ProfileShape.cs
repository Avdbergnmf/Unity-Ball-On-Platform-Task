using UnityEngine;


namespace MLNLab.Tasks
{
    /// <summary>
    /// A 2D “track” profile, parameterized by arc‐length q (signed distance along the curve
    /// from the bottom/zero point).  All implementing shapes must know their total half–length
    /// MaxQ, and be able to map q->(x,y), as well as give slope and tangent angle at q.
    /// </summary>
    public abstract class ProfileShape : MonoBehaviour
    {
        /// <summary>
        /// Maximum absolute arc‐length before the ball “escapes” the profile.
        /// </summary>
        public abstract float qMax { get; }

        public float visualRenderingOffset = 0.0f;
        public float qMaxVisual => qMax + visualRenderingOffset;

        /// <summary>
        /// Given signed arc‐length q ∈ [–MaxQ, +MaxQ], returns the world‐space (x,y)
        /// of the profile, assuming bottom-centre at (0,0).
        /// </summary>
        public abstract Vector2 GetXY(float q);

        /// <summary>
        /// Signed slope dy/dx at that point.
        /// </summary>
        public abstract float GetSlope(float q);

        /// <summary>
        /// Tangent angle (radians) from horizontal: arctan(dy/dx).
        /// </summary>
        public virtual float GetTangentAngle(float q)
            => Mathf.Atan(GetSlope(q));

        /// <summary>
        /// Given a world‐space x, return the signed arc‐length q along the curve
        /// whose GetXY(q).x == x.  Must satisfy q ∈ [–MaxQ, +MaxQ].
        /// </summary>
        public abstract float GetQFromX(float x);
    }
}