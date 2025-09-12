using System.Collections.Generic;
using UXF;

namespace MLNLab.Tasks
{
    /// <summary>
    /// Logs per–frame gameplay data while the balancing task is running:
    /// • ball position (x y z)  
    /// • ball-in-bowl flag  
    /// • cumulative time-in-bowl  
    /// • player level & score (from <see cref="PelvisControlGameManager"/>)  
    /// • bowl centre position (x y z)  
    /// • x-distance to left/right edges of the ramp
    /// </summary>
    public class SimulationTracker : Tracker
    {
        private PelvisControlGameManager pelvisControl;

        public override string MeasurementDescriptor => "simulation";

        private static readonly string[] _customHeader =
        {
            "simulation_time",
            "p","dt",
            "q","qd",
            "gap",
            "simulating"
        };

        float p, dt, q, qd, simTime;
        bool gap, simulating;

        public override IEnumerable<string> CustomHeader => _customHeader;


        private void Awake()
        {
            pelvisControl ??= FindFirstObjectByType<PelvisControlGameManager>();

            // We will decide when to store rows, so use Manual mode
            updateType = TrackerUpdateType.Manual;
        }

        public void RecordP(float p, float simTime)
        {
            RecordStep(p, 0, 0, 0, false, simTime, false);
        }

        public void RecordStep(Step step, float _q, float _qd)
        {
            RecordStep(step.p, step.dt, _q, _qd, step.gap, step.simTime, true);
        }

        public void RecordStep(float _p, float _dt, float _q, float _qd, bool _gap = false, float _simTime = 0.0f, bool _simulating = true) // we call this from the physics simulation code
        {
            // Only log while the *game* is running and the tracker is Recording
            if (Recording && pelvisControl != null && pelvisControl.State == PelvisControlGameManager.GameState.Started)
            {
                simTime = _simTime;
                p = _p; dt = _dt; gap = _gap;
                q = _q; qd = _qd;
                simulating = _simulating;
                RecordRow();
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        // Tracker core
        // ─────────────────────────────────────────────────────────────────────
        protected override UXFDataRow GetCurrentValues()
        {
            var row = new UXFDataRow
            {
                ("simulation_time", simTime),
                ("p",   p),
                ("dt",  dt),
                ("q",   q),
                ("qd",  qd),
                ("gap", gap),
                ("simulating", simulating)
            };

            return row;
        }
    }
}