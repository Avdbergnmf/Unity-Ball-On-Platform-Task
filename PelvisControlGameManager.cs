using UnityEngine;
using UnityEngine.Events;

namespace MLNLab.Tasks
{
    [System.Serializable]
    public class FloatEvent : UnityEvent<float> { }

    /// <summary>
    /// <b>PelvisCenteringTask</b> – now with Score + Level editable from the Inspector via
    /// C# auto‑properties (Unity 2020.2 + supports <c>[field:SerializeField]</c>).
    /// </summary>
    public class PelvisControlGameManager : MonoBehaviour
    {
        #region === Gameplay State ============================================================
        public enum GameState { Stopped, Started, Paused }
        [SerializeField, Tooltip("Current game state (read‑only).")]
        private GameState state = GameState.Stopped;
        public GameState State => state;
        public bool Started => state == GameState.Started;

        // Unity will draw these because we target the *backing field* of the auto‑prop.
        [field: SerializeField, Tooltip("Current Score (editable in Inspector)."), Min(0)]
        public float Score { get; private set; } = 0.0f;

        [field: SerializeField, Tooltip("Current Level (editable in Inspector)."), Min(0)]
        public int Level { get; private set; } = 1;

        public bool startOnReset = false;
        #endregion

        #region === Inspector Refs / Settings ==================================================
        [Header("Refs")]
        [SerializeField] private UDP.BaseUDPInterfacer udp = null;
        [SerializeField] private string pelvisPosName = "PelvisPos";
        [SerializeField] private string lokomatTimeName = "lokomatTime";

        [Header("Pelvis Settings")]
        [SerializeField] private float centerPosition = 0f;
        [SerializeField] private float gain = -1f; // UI usually faces participant
        [SerializeField] private float offset = 0f;
        public float Gain => gain;
        public float CenterPosition => centerPosition;

        [Header("Events")]
        public UnityEvent OnGameStart;
        public UnityEvent OnGamePaused;
        public UnityEvent OnGameResumed;
        public UnityEvent OnGameReset;
        public UnityEvent OnGameStopped;
        [Header("Float Events")]
        public FloatEvent OnAdvanceLevel;
        public FloatEvent OnChangeLevel;
        public FloatEvent OnPointsAdded;
        public FloatEvent OnChangeScore;

        #endregion

        #region === Pelvis Helpers ============================================================
        public float CurrentPelvisPosition { get; private set; }
        public float CurrentSimulationTime { get; private set; }
        public float RelativePelvisPosition => CurrentPelvisPosition - centerPosition;
        
        // ─── PelvisCenteringTask.cs  (or a helper class) ─────────────────────
        private float lastLokomatTime = float.NaN;
        public bool ReceivedNew
        {
            get
            {
                float t = udp.GetValueByName(lokomatTimeName);
                bool fresh = !Mathf.Approximately(t, lastLokomatTime);
                lastLokomatTime = t;
                return fresh;
            }
        }

        #endregion

        #region === MonoBehaviour =============================================================

        private void FixedUpdate()
        {
            if (state != GameState.Started || udp == null) return;

            // Update state - simple and clean
            CurrentSimulationTime = udp.GetValueByName(lokomatTimeName);
            CurrentPelvisPosition = gain * udp.GetValueByName(pelvisPosName) + offset;
        }
        #endregion

        #region === Game‑flow API ==============================================================

        public void StartGame()
        {
            if (state == GameState.Started) return;
            state = GameState.Started;
            OnGameStart?.Invoke();
        }

        public void PauseGame()
        {
            if (state != GameState.Started) return;
            state = GameState.Paused;
            OnGamePaused?.Invoke();
        }

        public void ResumeGame()
        {
            if (state != GameState.Paused) return;
            state = GameState.Started;
            OnGameResumed?.Invoke();
        }

        public void StopGame()
        {
            if (state == GameState.Stopped) return;
            state = GameState.Stopped;
            OnGameStopped?.Invoke();
        }

        public void ResetGame(bool forceStart = false, int startLevel = 0, float startScore = 0.0f)
        {
            OnGameReset?.Invoke();

            SetScore(startScore);
            SetLevel(startLevel);

            StopGame();

            if (startOnReset || forceStart)
                StartGame();
        }
        #endregion

        #region === Score & Level API ==========================================================
        public void AddPoints(float amount)
        {
            OnPointsAdded?.Invoke(amount);      // <─ fire event with delta
            SetScore(Score + amount);
        }
        public void SetScore(float value)
        {
            Score = Mathf.Max(0, value);
            OnChangeScore?.Invoke(Score);
        }
        public void AdvanceLevel()
        {
            Level++;
            OnAdvanceLevel?.Invoke(Level);
            OnChangeLevel?.Invoke(Level);
        }

        public void SetLevel(int value)
        {
            Level = Mathf.Max(0, value);
            OnChangeLevel?.Invoke(Level);
        }
        #endregion

#if UNITY_EDITOR
        // Quality-of-life: right-click on the component header -> "Start Game"
        [ContextMenu("Start Game")]
        private void StartWithEditor() => StartGame();
        [ContextMenu("Stop Game")]
        private void StopWithEditor() => StopGame();
        [ContextMenu("Pause Game")]
        private void PauseWithEditor() => PauseGame();
        [ContextMenu("Resume Game")]
        private void ResumeWithEditor() => ResumeGame();
        [ContextMenu("Reset Game")]
        private void ResetWithEditor() => ResetGame();
#endif
    }
}
