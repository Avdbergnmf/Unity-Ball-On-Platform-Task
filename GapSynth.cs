using System.Collections.Generic;
using UnityEngine;

namespace MLNLab.Tasks
{
    public readonly struct Step
    {
        public readonly float simTime; // simulation time (passed for logging)
        public readonly float dt;      // time step (s)
        public readonly float p;       // plate position (m)
        public readonly bool gap;       // was it a gap ?

        public Step(float dt, float p, bool gap = false, float simTime = 0.0f) { this.dt = dt; this.p = p; this.gap = gap; this.simTime = simTime; }
    }

    public sealed class GapSynth 
    {
        private readonly float maxGap;          // seconds
        private readonly float tol;
        private float tPrev = float.NaN;
        private float pPrev;

        public GapSynth(float maxGap = 1f, float tol = 1.5f)
        {
            this.maxGap = maxGap;
            this.tol = tol;
        }

        /// <summary>Return 0…N steps that fill the time since last call.</summary>
        public List<Step> Process(float tNow, float pNow, bool firstFrame = false, float dtNom = 0.01f)
        {
            if (float.IsNaN(tPrev))            // first packet ever
                { tPrev = tNow; pPrev = pNow; }

            float dt = tNow - tPrev;
            if (dt <= 0f) return new List<Step> { new Step(0f, pNow, false, tNow) };          // duplicate / bad timestamp

            // ----------------------------------------------------------------

            List<Step> steps = new List<Step>();

            if (firstFrame || dt > maxGap) // act as it its just 1 frame with dt=dtNom
            {
                steps.Add(new Step(dtNom, pNow, false, tNow));
            }
            else if (dt <= tol * dtNom)
            {
                steps.Add(new Step(dt, pNow, false, tNow));
            }
            else
            {
                // Synthesise (nMissing) frames of size dtNom at constant v
                int nMissing = Mathf.FloorToInt(dt / dtNom) - 1;
                if (nMissing <= 0)
                {
                    steps.Add(new Step(dt, pNow, false, tNow)); // we dont really have enough time for an interpolation
                }
                else
                {
                    float v = (pNow - pPrev) / dt;   // constant velocity
                    float tCur = tPrev;
                    float pCur = pPrev;
                    Debug.Log($"Gap filling of {nMissing} frames.");
                    for (int i = 0; i < nMissing; i++)
                    {
                        pCur += v * dtNom;
                        steps.Add(new Step(dtNom, pCur, true, tCur));
                        tCur += dtNom;
                    }
                    // final partial step
                    float dtLast = tNow - tCur;
                    steps.Add(new Step(dtLast, pNow, true, tNow));
                }
            }

            // Update history
            tPrev = tNow;
            pPrev = pNow;
            return steps;
        }
    }
}
