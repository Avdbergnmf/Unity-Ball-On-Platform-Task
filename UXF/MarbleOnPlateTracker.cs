using UnityEngine;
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
    public class MarbleOnPlateTracker : Tracker
    {
        // ─────────────────────────────────────────────────────────────────────
        // Inspector references
        // ─────────────────────────────────────────────────────────────────────
        [Header("References")]
        private MarblePhysicsSimulation physics;
        private MarbleOnPlateGameManager balancingGame;
        private PelvisControlGameManager pelvisControl;
        private ShapeGenerator generator;

        // ─────────────────────────────────────────────────────────────────────
        // Tracker metadata
        // ─────────────────────────────────────────────────────────────────────
        public override string MeasurementDescriptor => "ball_game";

        private static readonly string[] _customHeader =
        {
            "ball_x","ball_y",
            "ball_in_bowl",
            "time_in_bowl",
            "score",
            "level",
            "pInput",
            "bowl_x","bowl_y",
            "dist_left_x","dist_right_x",
            "dist_to_esc",
            "pX","pVel","pAcc","q","qd","qdd"
        };
        public override IEnumerable<string> CustomHeader => _customHeader;

        // ─────────────────────────────────────────────────────────────────────
        // Unity lifecycle
        // ─────────────────────────────────────────────────────────────────────
        private void Awake()
        {
            // If refs weren't wired in the Inspector, try finding them
            balancingGame ??= FindFirstObjectByType<MarbleOnPlateGameManager>();
            pelvisControl ??= FindFirstObjectByType<PelvisControlGameManager>();
            generator ??= FindFirstObjectByType<ShapeGenerator>();
            physics ??= FindFirstObjectByType<MarblePhysicsSimulation>();

            // We will decide when to store rows, so use Manual mode
            updateType = TrackerUpdateType.Manual;
        }

        private void FixedUpdate()
        {
            // Only log while the *game* is running and the tracker is Recording
            if (Recording && pelvisControl != null && pelvisControl.State == PelvisControlGameManager.GameState.Started)
            {
                RecordRow();
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        // Tracker core
        // ─────────────────────────────────────────────────────────────────────
        protected override UXFDataRow GetCurrentValues()
        {
            // Safe defaults
            Vector3 ballPos = Vector3.zero;
            bool inBowl = false;
            float distToEsc = 999f;
            float timeIn = 0f;
            float score = 0f;
            int level = 0;
            Vector3 bowlC = Vector3.zero;
            float distLeftX = 0f;
            float distRightX = 0f;
            float pInput = 0f;
            
            // Raw physics state defaults
            float pX = 0f;
            float pVel = 0f;
            float pAcc = 0f;
            float q = 0f;
            float qd = 0f;
            float qdd = 0f;

            // --- read from BalancingGameManager ----------------------------
            if (balancingGame != null)
            {
                ballPos = physics.BallPosition();
                inBowl = physics.BallInTrack;
                timeIn = balancingGame.TimeInBowl;
                //timeToEsc = ball.T_esc;
                distToEsc = physics.D_esc;
                
                // Get raw physics state
                var state = physics.GetState();
                if (state.Count >= 6)
                {
                    pX = state[0];
                    pVel = state[1];
                    pAcc = state[2];
                    q = state[3];
                    qd = state[4];
                    qdd = state[5];
                }
            }

            // --- score & level from PelvisCenteringTask --------------------
            if (pelvisControl != null)
            {
                score = pelvisControl.Score;
                level = pelvisControl.Level;
                pInput = pelvisControl.CurrentPelvisPosition;
            }

            // --- bowl centre + edge distances ------------------------------
            if (generator != null)
            {
                var shape = generator.Shape;

                bowlC = generator.transform.position;
                var leftMaxPos = shape.GetXY(-shape.qMax);
                var rightMaxPos = shape.GetXY( shape.qMax);
                distLeftX = ballPos.x - leftMaxPos.x;
                distRightX = ballPos.x - rightMaxPos.x;
            }

            // Build and return the data row (order == _customHeader)
            var row = new UXFDataRow
            {
                ("ball_x",          ballPos.x),
                ("ball_y",          ballPos.y),
                ("ball_in_bowl",    inBowl),
                ("time_in_bowl",    timeIn),
                ("score",           score),
                ("level",           level),
                ("pInput",          pInput),
                ("bowl_x",          bowlC.x),
                ("bowl_y",          bowlC.y),
                ("dist_left_x",     distLeftX),
                ("dist_right_x",    distRightX),
                ("dist_to_esc",     distToEsc),
                ("pX",              pX),
                ("pVel",            pVel),
                ("pAcc",            pAcc),
                ("q",               q),
                ("qd",              qd),
                ("qdd",             qdd)
            };

            return row;
        }
    }
}