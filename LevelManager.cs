using UnityEngine;
using System.Collections.Generic;
using UXF;

namespace MLNLab.Tasks
{
    // Handles scoring and leveling logic, as well as the UI to display this information
    public class LevelManager : MonoBehaviour
    {
        //[Header("References")]
        private PelvisControlGameManager pelvisControl = null;
        private TrialInfoBar infoBar = null;
        private ShapeGenerator generator = null;
        private CircularProfileShape shape = null;

        [Header("Settings")]
        [SerializeField] private List<float> difficultyLevels = new List<float>();
        [Tooltip("How many seconds must the ball stay in the bowl before advancing to the next level.")]
        [SerializeField] private float timeInBowlToAdvance = 30f;
        [SerializeField] private float timeToAdvance = 60f;

        [Tooltip("If checked, the level resets to 0 on ball loss.")]
        [SerializeField] private bool resetLevelOnBallLost = false;

        [SerializeField] public bool enableLevelAdvancing = false;

        [Header("Generate Levels")]
        [SerializeField] float lStart = 0.3f;
        [SerializeField] float lEnd = 0.0f;
        [SerializeField] int nLevels = 10;

        [ContextMenu("GenerateLevels")]
        public void GenerateLevels()
        {
            difficultyLevels.Clear(); // Start fresh

            float stepSize = (lStart - lEnd) / (nLevels - 1);

            for (int i = 0; i < nLevels; i++)
            {
                float level = lStart - stepSize * i;
                difficultyLevels.Add(level);
            }
        }

        private void Awake()
        {
            if (!pelvisControl) pelvisControl = FindFirstObjectByType<PelvisControlGameManager>();
            if (!infoBar) infoBar = FindFirstObjectByType<TrialInfoBar>();
            if (!generator) generator = FindFirstObjectByType<ShapeGenerator>();
            if (!shape) shape = (CircularProfileShape)generator.Shape;

            if (pelvisControl)
            {
                pelvisControl.OnGameStart.AddListener(SetShape);
                pelvisControl.OnChangeLevel.AddListener(SetShape);
            }
        }

        /// <summary>
        /// Returns the current difficulty data (bowl shape parameters).
        /// </summary>
        public float CurrentDifficulty
        {
            get
            {
                if (difficultyLevels.Count == 0) return 0.0f;
                if (pelvisControl == null) return 0.0f;

                return difficultyLevels[Mathf.Clamp(pelvisControl.Level, 0, difficultyLevels.Count - 1)];
            }
        }

        public float TimeInBowlToAdvance => timeInBowlToAdvance;
        public float TimeToAdvance => timeToAdvance;
        public bool ResetLevelOnBallLost => resetLevelOnBallLost;

        /// <summary>
        /// Moves to the next difficulty level if possible.
        /// </summary>
        public void AdvanceLevel()
        {
            if (pelvisControl == null && difficultyLevels == null)
                return;

            if (pelvisControl.Level < difficultyLevels.Count - 1)
            {
                pelvisControl.AdvanceLevel();
                SetShape();
                UpdateInfoBar();
            }
            else
            {
                Debug.Log("Max level already reached, not advancing level.");
            }
        }

        public void SetShape(float dummy) // just so we can pass it to our float event thing
        {
            SetShape();
        }

        public void SetShape()
        {
            if (shape == null) return;

            // Scaling 1 param for the difficulty is enough.
            shape.arcDegrees = CurrentDifficulty;

            if (generator == null) return;

            generator.Generate();
        }

        public void UpdateInfoBar()
        {
            if (pelvisControl != null && difficultyLevels != null)
                infoBar.UpdateDifficulty(pelvisControl.Level, difficultyLevels.Count);
        }


        /// <summary>
        /// Adds timeInBowl to our total score.
        /// </summary>
        public void AddScore(float timeInBowl)
        {
            float pointsGained = timeInBowl;
            pelvisControl.AddPoints(pointsGained);
            Debug.Log($"Ball stayed in bowl for {timeInBowl:F1}s => +{pointsGained} points. Total Score: {pelvisControl.Score:F1}");
        }
    }
}