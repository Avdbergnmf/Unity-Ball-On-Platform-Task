using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace MLNLab.Tasks
{
    [RequireComponent(typeof(PlateController))]
    public class MarblePhysicsSimulation : MonoBehaviour
    {
        [Header("References")]
        private PlateController plateCtrl;
        private ShapeGenerator generator;  // Uses abstract class for flexibility
        private ProfileShape shape;
        [SerializeField] private GameObject ballPrefab;
        private PelvisControlGameManager pelvisControl;
        private SimulationTracker tracker;
        [SerializeField] private bool useUDP = true;

        public float tNow => useUDP ? pelvisControl.CurrentSimulationTime : Time.time;
        public float pNow => useUDP ? pelvisControl.CurrentPelvisPosition : plateCtrl.RelativePos.x;

        [Header("Ball / Physics")]
        public float radiusBall = 0.15f;     // visual sphere radius
        public float mu_d = 0.03f;     // dynamic friction coefficient
        public float mu_s = 0.05f;     // static friction coefficient
        public float d = 0.0f; // viscous damping
        public float g = 9.81f;

        [Header("Escape sequence")]
        [SerializeField] private float escapeOffset = 0.0f; // added distance for q before escaping (useful to account for ballradius somewhat so ball doesnt fall through surface).
        [SerializeField] private float hoverTime = 1.0f;
        [SerializeField] private float redropTime = 0.5f;
        [SerializeField] private float freeFallTime = 0.5f;
        [SerializeField] private float respawnHeight = 1.0f;

        [Header("Controls")]
        public bool doSimulation = true;
        private bool simPaused = true;

        [Header("Events")]
        //public UnityEvent OnStart;
        public UnityEvent OnEscape;

        /* read-only inspector info (debugging) */
        [Header("Read-only")]
        [SerializeField] private float q;           // current local position along shape  (m)
        [SerializeField] private float qd;          // current local speed along shape     (m/s)
        [SerializeField] private float qdd;         // current local acceleration along shape (m/s^2)
        [SerializeField] public float D_esc;          // remaining angle till rim


        public bool BallInTrack => (currentBall != null && mode == Mode.Sim);
        public Vector3 BallPosition() => currentBall ? currentBall.transform.position
                                                     : Vector3.zero;

        // Private
        private GameObject currentBall;
        private GapSynth gapSynth;      // If we are missing frames, we update with constant v (mitigate problems with Unity freezing)
        private const float MAX_GAP = 1f;   // 1-second ceiling (above this, we just ignore the gap)

        private enum Mode { Sim, FreeFall, ReDrop, Disabled }
        private Mode mode = Mode.Disabled;

        /* plate kinematics cache */
        float pX, prevPX, prevPV;
        float pVel, pAcc;

        public List<float> GetState(){
            return new List<float> {pX, pVel, pAcc, q, qd, qdd};
        }

        //private KalmanPlate kf;
        private Coroutine sdCalcCoroutine;

        /* ==================================================================
         *  INITIALISATION
         * =================================================================*/
        private void Awake()
        {
            pelvisControl ??= FindFirstObjectByType<PelvisControlGameManager>();
            plateCtrl ??= FindFirstObjectByType<PlateController>();
            generator ??= FindFirstObjectByType<ShapeGenerator>();
            tracker ??= FindFirstObjectByType<SimulationTracker>();
            if (!shape && generator) shape = generator.Shape;

            if (!currentBall) SpawnBall();

            //kf = new KalmanPlate(sigmaA: 1.0f, sigmaM: 0.00001f); // SD ~0.6e-6 ~ 0.1e-5
            gapSynth = new GapSynth(MAX_GAP, 1.5f);

            DisableSimulation();          // start paused
        }

        private void OnEnable() { if (currentBall) ResetBall(); }
        private void OnValidate() { if (currentBall) ResetBall(); }

        private void Start()
        {
            if (pelvisControl != null)
            {
                // Add cup generator events
                pelvisControl.OnGameStart.AddListener(generator.Generate);
                pelvisControl.OnGameStart.AddListener(generator.Show);
                pelvisControl.OnGameStopped.AddListener(generator.Hide);

                // And the simulation events
                pelvisControl.OnGameStart.AddListener(EnableSimulation);
                pelvisControl.OnGameStopped.AddListener(DisableSimulation);

                // and pausing and resuming
                pelvisControl.OnGamePaused.AddListener(DisableSimulation);
                pelvisControl.OnGameResumed.AddListener(EnableSimulation);
            }
        }

        public void SpawnBall()
        {
            if (currentBall) Destroy(currentBall);

            currentBall = Instantiate(ballPrefab);
            currentBall.name = "Ball";
            currentBall.transform.localScale = Vector3.one * radiusBall * 2f;
        }

        /* ------------------------------------------------------------------ */
        public void StartGame(float startTheta = 0f)
        {
            SetBall(startTheta);
            //OnStart.Invoke();
        }

        public void ResetBall() => SetBall(0f);

        private void SetBallParent()
        {
            // Set the parent once we set the ball (this is not done on instantiation, so that it's redropping moves independently from the plateCtrl).
            if (currentBall != null)
                currentBall.transform.parent = transform;
        }

        private void RemoveBallParent()
        {
            // Set the parent once we set the ball (this is not done on instantiation, so that it's redropping moves independently from the plateCtrl).
            if (currentBall != null)
                currentBall.transform.parent = null;
        }

        private void SetBall(float startPos)
        {
            if (!ShapeCheck()) return;

            q = Mathf.Clamp(startPos, -shape.qMax + 1e-4f, shape.qMax - 1e-4f);
            qd = 0f;

            prevPX = pNow;
            prevPV = 0f;

            SetBallParent();

            UpdateBallVisual();
            mode = Mode.Sim;
        }

        /* ==================================================================
         *  FIXED-STEP SIMULATION
         * =================================================================*/
        private void FixedUpdate()
        {
            if (!doSimulation || mode != Mode.Sim)
            {
                simPaused = true; // if we pause for any reason, we need to know this for our gap patcher
                tracker.RecordP(pNow, tNow); // record p also when we are not simulating.
                return;
            }
            
            if (mode == Mode.Sim) Simulate();
        }

        private bool ShapeCheck()
        {
            if (generator == null) return false;
            // try once to retrieve it.
            if (shape == null)
                shape = generator.Shape;
            if (shape == null) return false;
            else return true;
        }

        /* -------- core physics integration ---------- */
        private void Simulate()
        {
            if (!ShapeCheck()) return;

            float dt = Time.fixedDeltaTime;
            //SimulateStep(pMeas, dt);
            //tracker.RecordStep(pMeas, dt, q, qd);
            //float dt = Time.fixedDeltaTime;              // your physics step
            //bool newPacket = task.ReceivedNew;                // <- your way to know if pMeas belongs to *this* frame
            //kf.Step(dt, newPacket ? (float?)pMeas : null);
            //SimulateStep(kf.Position, dt);

            bool firstFrame = simPaused; // if we are still reading as paused, it means this is the first frame of the simulation

            foreach (var step in gapSynth.Process(tNow, pNow, firstFrame, dt))
            {
                SimulateStep(step.p, step.dt);
                tracker.RecordStep(step, q, qd);
            }

            // If we have done at least 1 frame, the sim is no longer paused
            simPaused = false;
        }

        /// <summary>Advance ball for a single time-step (platePos p, size dt).</summary>
        private void SimulateStep(float platePos, float dt)
        {
            if (dt <= 0f) return;                          // safety
            if (mode != Mode.Sim) return;                  // just to be sure, and to catch escapes during a gap

            /* plate kinematics --------------------------------------------------- */
            pX = platePos;
            pVel = (pX - prevPX) / dt;
            pAcc = (pVel - prevPV) / dt;
            prevPX = platePos; prevPV = pVel;

            /* slope, forces, friction -------------------------------- */
            float theta = shape.GetTangentAngle(q); /* Calculate angle from horizontal - arctan of slope */
            /* forces projected along the surface tangent */
            float tangentialAcc = -g * Mathf.Sin(theta)     // gravity component along slope
                                - pAcc * Mathf.Cos(theta);  // horizontal drive component along slope

            float normal = g * Mathf.Cos(theta);
            bool moving = Mathf.Abs(qd) > 1e-4f;
            float maxStatF = mu_s * normal;

            /* Apply appropriate friction model */
            if (moving)
            {
                tangentialAcc -= mu_d * normal * Mathf.Sign(qd);
                tangentialAcc -= d * qd;
            }
            else if (Mathf.Abs(tangentialAcc) < maxStatF) { tangentialAcc = 0f; qd = 0f; }

            /* integrate ---------------------------------------------------------- */
            qdd = tangentialAcc;
            qd += qdd * dt;
            q += qd * dt;

            /* escape test -------------------------------------------------------- */
            D_esc = shape.qMax - Mathf.Abs(q);
            if (Mathf.Abs(q) - escapeOffset > shape.qMax)
            {
                BeginEscape(GetBallVelocity());
                return;
            }

            UpdateBallVisual();
        }

        public Vector2 GetBallVelocity()
        {
            if (!ShapeCheck()) return new Vector2(0.0f, 0.0f);

            // Transform velocity from tangential to global coordinates
            float theta_escape = Mathf.Atan(shape.GetSlope(Mathf.Sign(q) * shape.qMax));
            float vx = qd * Mathf.Cos(theta_escape) + pVel;   // add cup's own velocity
            float vy = qd * Mathf.Sin(theta_escape);          // positive = upward

            return new Vector2(vx, vy);
        }

        /* ==================================================================
         *  ESCAPE FLOW  (same idea as old script)
         * =================================================================*/
        public void BeginEscape(Vector2 vel)
        {
            RemoveBallParent();

            mode = Mode.FreeFall;
            OnEscape.Invoke();
            StartCoroutine(EscapeRoutine(vel));
        }

        private IEnumerator EscapeRoutine(Vector2 vel)
        {

            /* give it a rigidbody so physics takes over */
            var rb = currentBall.AddComponent<Rigidbody>();
            rb.useGravity = true;
            rb.linearVelocity = new Vector3(vel.x, vel.y, 0f);

            yield return new WaitForSeconds(freeFallTime);

            if (mode == Mode.FreeFall)
                BeginRedrop(rb);
        }

        private void BeginRedrop(Rigidbody rb = null)
        {
            if (rb) Destroy(rb);

            mode = Mode.ReDrop;
            StartCoroutine(RedropAnim());
        }

        private IEnumerator RedropAnim()
        {
            Vector3 startPos = new Vector3(plateCtrl.StartPos.x, // bottom-centre of starting position of plate visual
                                          plateCtrl.StartPos.y + respawnHeight, // start above the center
                                          plateCtrl.StartPos.z);
            currentBall.transform.position = startPos;

            float a = 2f * respawnHeight / (redropTime * redropTime);   // we scale acceleration based on height and time so that it takes exactly redropTime amount of s to hit the plate.
            float t = 0f;

            yield return new WaitForSeconds(hoverTime);

            while (mode == Mode.ReDrop)
            {
                t += Time.deltaTime;
                if (t > redropTime) t = redropTime;

                float y = startPos.y - 0.5f * a * t * t;
                currentBall.transform.position =
                        new Vector3(startPos.x, y, startPos.z);

                /* predict next frame’s Y and test against cup surface */
                float tNext = Mathf.Min(t + Time.deltaTime, redropTime);
                float nextY = startPos.y - 0.5f * a * tNext * tNext;

                MonitorRedrop(nextY);

                yield return null;
            }
        }

        void MonitorRedrop(float nextBallY)
        {
            if (!ShapeCheck()) return;

            // 1) world‐space relative X
            float relX = currentBall.transform.position.x
                       - plateCtrl.transform.position.x;

            // 2) invert X -> arc‐length qLanding
            float qLanding = shape.GetQFromX(relX);

            // 3) get true surface Y at that q
            Vector2 xy = shape.GetXY(qLanding);
            float surfaceY = plateCtrl.transform.position.y
                           + xy.y
                           + radiusBall;

            // 4) if the ball would go below the surface here, it lands:
            if (nextBallY <= surfaceY)
            {
                if (Mathf.Abs(qLanding) < shape.qMax)
                {   // landed inside → resume simulation at qLanding
                    StartGame(qLanding);
                }
                else
                {   // still past the rim -> drop again
                    StopAllCoroutines();
                    float vy = (nextBallY - currentBall.transform.position.y)
                               / Time.fixedDeltaTime;
                    BeginEscape(new Vector2(0, vy));
                }
            }
        }

        /* ================================================================= */
        /*  GEOMETRY HELPERS                                                 */
        /* ================================================================= */

        private void UpdateBallVisual(bool useNormal = true) 
        {
            if (!ShapeCheck()) return;

            // Get Base position
            Vector2 xy = shape.GetXY(q);
            Vector3 basePos = plateCtrl.transform.position + new Vector3(xy.x, xy.y, 0f);

            if (useNormal)
            {
                Vector2 normal2 = new Vector2(-shape.GetSlope(q), 1f).normalized;
                Vector3 normal3 = new Vector3(normal2.x, normal2.y, 0f);
                basePos += normal3 * radiusBall;
            }
            else
                basePos += radiusBall * Vector3.up; // this looks off is the slope angle is steep, but behaves more cleanly and looks better in most cases (the underlying physics are the same anyway)


            // Apply pos and rot
            currentBall.transform.position = basePos;
            float spinRad = -q / radiusBall;
            currentBall.transform.localRotation =
                Quaternion.Euler(0f, 0f, spinRad * Mathf.Rad2Deg);
        }

        /* ==================================================================
         *  EXTERNAL API
         * =================================================================*/
        public void DisableSimulation()
        {
            mode = Mode.Disabled;
            if (currentBall) currentBall.SetActive(false);

            doSimulation = false;
        }

        public void EnableSimulation()
        {
            mode = Mode.Sim;

            if (!currentBall) SpawnBall();
            if (currentBall) currentBall.SetActive(true);

            doSimulation = true;

            BeginRedrop(currentBall.GetComponent<Rigidbody>());
        }



        // For outputting the SD of the tracker for kalman filter calibration.
        public void GetSD()
        {
            StartAveragingCoroutine();
        }

        void StartAveragingCoroutine()
        {
            if (sdCalcCoroutine != null)
            {
                StopCoroutine(sdCalcCoroutine);
            }
            sdCalcCoroutine = StartCoroutine(AverageTrackerPositionsCoroutine());
        }

        IEnumerator AverageTrackerPositionsCoroutine()
        {
            Debug.Log("Calibration started.");
            List<float> pos = new List<float>();

            float startTime = Time.time;
            while (Time.time - startTime <= 5.0f)
            {
                pos.Add(pelvisControl.CurrentPelvisPosition);
                yield return null;
            }

            float sd = CalculateStandardDeviation(pos);
            Debug.Log($"Standard deviation for pos = {sd} m.");
        }

        float CalculateAverage(List<float> positions)
        {
            float sum = 0.0f;
            foreach (float pos in positions)
            {
                sum += pos;
            }
            return sum / positions.Count;
        }

        float CalculateStandardDeviation(List<float> positions)
        {
            float avg = CalculateAverage(positions);
            float sumOfSquares = 0f;
            foreach (float pos in positions)
            {
                sumOfSquares += Mathf.Pow(pos - avg, 2.0f);
            }
            return Mathf.Sqrt(sumOfSquares / positions.Count);
        }

    }
}
