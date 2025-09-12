using UnityEngine;
using MLNLab.UI;

namespace MLNLab.Tasks
{
    /// <summary>
    /// Manages ball-balancing gameplay, scoring and level progression.
    /// Now also supports a global “time-to-advance” rule that can advance
    /// the level after a fixed amount of game time, regardless of ball
    /// state / score.
    /// </summary>
    public class MarbleOnPlateGameManager : MonoBehaviour
    {
        #region === Inspector References ======================================================
        [Header("References")]
        [SerializeField] private Canvas gameUI = null;
        [SerializeField] private TMPTextSetter timeText = null;   // UI
        private LevelManager levelManager;
        private PelvisControlGameManager pelvisControl;
        private MarblePhysicsSimulation physics;
        [SerializeField] private bool ResetBallOnLevelUp = false;
        #endregion

        #region === Runtime State =============================================================
        private float timeInBowl = 0f;   // sec – counts only while ball is in the bowl
        private float currentLevelRunTime = 0f;   // sec – counts total run-time of the task
        public float TimeInBowl => timeInBowl;
        #endregion

        // ------------------------------------------------------------------------------

        public void SetLevelRunTime(float totalTrialTime = 0.0f)
        {
            var tAdvance = levelManager.TimeToAdvance;

            if (tAdvance > 0 && levelManager.enableLevelAdvancing)
            {
                int currentLevel = (int)Mathf.Floor(totalTrialTime / tAdvance);
                currentLevelRunTime = totalTrialTime - currentLevel * tAdvance;
                pelvisControl.SetLevel(currentLevel + pelvisControl.Level); // level should already be set, we just increase it from there based on the start time.
            }
        }

        private void enableUI()
        {
            gameUI.enabled = true;
        }
        private void disableUI()
        {
            gameUI.enabled = false;
        }

        private void Awake()
        {
            pelvisControl ??= FindFirstObjectByType<PelvisControlGameManager>();
            levelManager ??= FindFirstObjectByType<LevelManager>();
            physics ??= FindFirstObjectByType<MarblePhysicsSimulation>();
        }
        private void Start()
        {
            if (physics != null) 
                physics.OnEscape.AddListener(OnBallLost);

            if (pelvisControl != null)
            {
                pelvisControl.OnGameStart.AddListener(ResetTimers);
                pelvisControl.OnGameStart.AddListener(enableUI);

                pelvisControl.OnGameStopped.AddListener(OnBallLost);
                pelvisControl.OnGameStopped.AddListener(disableUI);
            }
        }

        private void Update()
        {
            if (pelvisControl == null || !pelvisControl.Started)
                return;                     // nothing to do while the game is idle

            /* -------- per-frame timers ------------------------------------------- */
            currentLevelRunTime += Time.deltaTime;

            if (physics.BallInTrack)
            {
                timeInBowl += Time.deltaTime;
                SetTimeText();

                // bowl-time–based level advance
                if (timeInBowl >= levelManager.TimeInBowlToAdvance &&
                    levelManager.enableLevelAdvancing)
                    LevelComplete(timeInBowl);
            }

            /* -------- game-time–based level advance ------------------------------ */
            float tAdvance = levelManager.TimeToAdvance;

            if (tAdvance > 0f && currentLevelRunTime >= tAdvance && levelManager.enableLevelAdvancing)
                LevelComplete(timeInBowl);
        }

        // ==============================================================================
        // Helpers
        // ==============================================================================

        /// <summary>
        /// Ball left the bowl – give partial score and maybe reset level.
        /// </summary>
        public void OnBallLost()
        {
            if (timeInBowl > 0f)
                levelManager.AddScore(timeInBowl);

            if (levelManager.ResetLevelOnBallLost)
                pelvisControl.SetLevel(0);

            timeInBowl = 0f;
            SetTimeText();
        }

        /// <summary>
        /// Ball stayed in long enough – give full score and advance level.
        /// </summary>
        private void LevelComplete(float timeInside)
        {
            levelManager.AddScore(timeInside);
            levelManager.AdvanceLevel();

            if (ResetBallOnLevelUp) physics.BeginEscape(physics.GetBallVelocity()); // let the ball fall so it can spawn again

            ResetTimers();
        }

        private void ResetTimers()
        {
            timeInBowl = 0f;
            currentLevelRunTime = 0f;
            SetTimeText();
        }

        private void SetTimeText()
        {
            if (timeText != null)
                timeText.SetText(timeInBowl);
        }
    }
}
