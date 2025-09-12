using System.Collections;
using UnityEngine;
using UXF;
using Debug = UnityEngine.Debug;
using MLNLab.UDP;
using MLNLab.VFX;
using TMPro;
using System.Linq;

namespace MLNLab.Tasks {
    /// <summary>
    /// Very messy script that manages the task / protocol in throughout the experiment. Just wanted one quick and dirty script to manage which elements need to enable, disable etc.
    /// </summary>
    public class ExperimentManagerMarbleGame : MonoBehaviour
    {
        private Session _session;
        private Trial _currentTrial;
        private Block _currentBlock;

        private bool _calibrated = false;

        [Header("References")]

        [SerializeField] private UDPInterfacerDisturbanceExperiment udpLokomat = null;

        [SerializeField] private VRIKCalibrationController calibrationManager;

        [SerializeField] private PelvisControlGameManager pelvisControl;
        [SerializeField] private MarbleOnPlateGameManager marbleOnPlate;
        [SerializeField] private QuestionnaireManager questionnaireManager;

        [SerializeField] private TrialInfoBar trialInfoBar;

        [SerializeField] private VisualizationManager visualizationManager;

        [SerializeField] private Canvas taskCanvas;

        [SerializeField] private LevelManager levelManager;
        [SerializeField] private TMP_Text lvlText = null;

        [Header("Events")]
        public FloatEvent OnChangeTrial;
        public FloatEvent OnChangeTrialTime;

        [Header("Re-init")]
        [SerializeField] private bool useReInitSettings = false;
        [SerializeField] private int startTrial = 0;
        [SerializeField] private float startTimeStartTrial = 0;

        [Header("Universal Settings")]
        [SerializeField] private float warmupTime = 180.0f;
        [SerializeField] private float baselineTrialTime = 300.0f;
        [SerializeField] private int baselineDifficulty = 3;

        [SerializeField] private float exoFamiliarizationTime = 180.0f;
        [SerializeField] private float standingFamiliarizationTime = 60.0f;
        [SerializeField] private float conditionFamiliarizationTime = 180.0f;
        [SerializeField] private float washoutTime = 300.0f;

        [SerializeField] private float trainingTime = 600.0f;
        [SerializeField] private int nTrainingTrials = 3;

        [Header("Debug Settings")]
        [SerializeField] private bool enableDebug = false;
        [SerializeField] private float debug_warmupTimeTime = 0.0f;
        [SerializeField] private float debug_baselineTrialTime = 5.0f;
        [SerializeField] private int debug_baselineDifficulty = 3;

        [SerializeField] private float debug_exoFamiliarizationTime = 0.0f;
        [SerializeField] private float debug_standingFamiliarizationTime = 0.0f;
        [SerializeField] private float debug_conditionFamiliarizationTime = 0.0f;
        [SerializeField] private float debug_washoutTime = 0.0f;

        [SerializeField] private float debug_trainingTime = 60.0f;
        [SerializeField] private int debug_nTrainingTrials = 2;

        [Header("ReadOnly")]
        [ReadOnly] public int currentTrialNr = 0;
        [ReadOnly] public float currentTrialTime = 0f;

        [Header("Custom Start Settings")]
        [SerializeField] private bool useCustomStartSettingsNextTrial = false; // note: this automatically turns off after 1 trial.
        [SerializeField] private float customTrialStartTime = 0.0f;
        [SerializeField] private float customStartScore = 0.0f;

        [Header("Editor Trial Navigation")]
        [SerializeField] private int targetTrialNumber = 1;

        // Time tracking using Time.fixedTime
        private float trialStartTime = 0f; // When the trial started (in fixedTime)
        private float trialStartTimeOffset = 0f; // Custom start time offset for trials
        private float trialDuration = 0f; // Duration of current trial
        private bool trialTimeActive = false; // Whether trial timing is active
        private float pausedElapsedTime = 0f; // Elapsed time when paused (to maintain continuity)
        
        public float TotalElapsedTime => trialTimeActive 
            ? Time.fixedTime - trialStartTime + trialStartTimeOffset 
            : pausedElapsedTime;

        // Settings getter shortcuts
        bool doTask => _currentTrial.settings.GetBool("task");
        bool doPerturbations => _currentTrial.settings.GetBool("pert");
        bool doVisualization => _currentTrial.settings.GetBool("viz");
        bool useExo => _currentTrial.settings.GetBool("exo");

        private void ResetTimeTracking()
        {
            trialTimeActive = false;
            trialStartTime = Time.fixedTime;
            trialStartTimeOffset = 0f;
            pausedElapsedTime = 0f;
            currentTrialTime = 0f;
            trialDuration = 0f;
        }

        private void FixedUpdate()
        {
            if (_currentTrial != null && _currentTrial.status == TrialStatus.InProgress)
            {
                currentTrialTime = TotalElapsedTime;

                trialInfoBar.UpdateTime(currentTrialTime);
                OnChangeTrialTime.Invoke(currentTrialTime);

                // Check if trial duration has been reached
                if (trialTimeActive && TotalElapsedTime >= trialDuration)
                {
                    Debug.Log($"Trial duration ({trialDuration:F1}s) reached, ending trial");
                    EndCurrentTrial();
                }
            }
        }

        // Retrieve the UXF session
        public void SetSession(Session session)
        {
            _session = session;
        }

        public void ApplySettings(Session session)
        {
            SetSession(session);

            if (_session == null)
            {
                Debug.LogError("No session has been set in the TaskManager.");
                return;
            }

            //var settings = _session.settings;
            GenerateSession();

            // Initialize the scene with some default settings
            DefaultStartSettings();

            if (useReInitSettings)
            {
                var _startTrial = startTrial - 1;
                if (_startTrial < 1) return; // trial 0 or 1 already starting there, so we return out

                _currentTrial = _session.GetTrial(_startTrial);
                _currentBlock = _currentTrial.block;

                useCustomStartSettingsNextTrial = true;
                customTrialStartTime = startTimeStartTrial;
            }
        }

        private void DefaultStartSettings()
        {
            visualizationManager.SetEnabled(false); 
            calibrationManager.EnableKneeTrackers(true); // we start with them enabled, as we will first select a walk speed with the exo on.
            calibrationManager.avatarType = GetParticipantGender();
            taskCanvas.enabled = false;
            pelvisControl.ResetGame();

            // Make sure we reset the trial time of the lokomat before we start any trials.
            udpLokomat.ResetTrial(true); // We reset the trial time, and stop it after
        }

        public void EndCalibrationPhase()
        {
            if (_calibrated) return;
            _calibrated = true;

            LogExtraParticipantDetails();

            GoToNextTrial();

            StartCurrentTrial();
            useReInitSettings = false;
        }

        // End the session
        public void EndSession()
        {
            if (_session == null)
            {
                Debug.LogError("No session has been set in the TaskManager, not ending session.");
                return;
            }

            _session.End();
        }

        /// <summary>
        /// Build the whole protocol in the order shown in the schematic
        /// (Baseline → Familiarisation x2 → Baseline + Exo → Training x3
        ///  → Wash-out → Retention → Transfer 1 → Transfer 2).
        /// Every stage is one UXF Block that contains a single time-based trial.
        /// All timings and options come from _session.settings.
        /// </summary>
        private void GenerateSession()
        {
            if (_session == null)
            {
                Debug.LogError("No session has been set in the TaskManager.");
                return;
            }

            // ────────────────────────────────────────
            // 1.  read the parameters once
            // ────────────────────────────────────────
            bool usePerturbations = _session.settings.GetBool("perturbations");
            bool useVisualisation = _session.settings.GetBool("visualization");

            // We save all the default settings in the session itself (if not found in trial / block, session settings will be used)
            _session.settings.SetValue("exo", false);
            _session.settings.SetValue("task", false);
            _session.settings.SetValue("startDifficulty", 0);
            _session.settings.SetValue("pert", false);
            _session.settings.SetValue("viz", false);
            _session.settings.SetValue("speed_factor", 1.0f);    // 80 % of preferred speed

            _session.settings.SetValue("do_questionnaire", false);


            // helper to reduce repetition
            Block MakeBlock(string phase, float timeSec, int nTrials = 1)
            {
                if (timeSec <= 0 || nTrials <= 0)
                {
                    Debug.Log("empty block, not creating it.");
                    return null;
                }
                Block b = _session.CreateBlock(nTrials);                   // one time-based trial
                b.settings.SetValue("phase", phase);                 // string identifier for later
                b.settings.SetValue("duration", timeSec);               // duration of the trial in sec
                return b;
            }

            // ────────────────────────────────────────
            // 1.  Warmup (exo, no task, VR on)
            // ────────────────────────────────────────
            {
                Block warmup = MakeBlock("warmup", enableDebug ? debug_warmupTimeTime : warmupTime); // to somewhat standardize this, we let participants walk for 3 minutes while selecting their preferred walk speed. Usually it takes a little bit of time to get used to the system, which scales the preferred walk speed.
                if (warmup != null)
                {
                    warmup.settings.SetValue("exo", true);
                    warmup.settings.SetValue("task", false);
                }
            }

            // ────────────────────────────────────────
            // 2.  Baseline (no exo, no task, VR on)
            // ────────────────────────────────────────
            {
                Block baseline = MakeBlock("baseline", enableDebug ? debug_baselineTrialTime : baselineTrialTime);
                if (baseline != null)
                {
                    baseline.settings.SetValue("exo", false);
                    baseline.settings.SetValue("task", false);
                    baseline.settings.SetValue("startDifficulty", enableDebug ? debug_baselineDifficulty : baselineDifficulty);
                }
            }

            // ────────────────────────────────────────
            // 3.  Familiarisation 1 – walking w/ exo + VR, no task
            // ────────────────────────────────────────
            {
                Block famWalk = MakeBlock("familiarisation_walk", enableDebug ? debug_exoFamiliarizationTime : exoFamiliarizationTime);

                if (famWalk != null)
                {
                    famWalk.settings.SetValue("exo", true);
                    famWalk.settings.SetValue("task", false);
                }
            }

            // ────────────────────────────────────────
            // 4.  Familiarisation 2 – standing + pelvis-control task
            // ────────────────────────────────────────
            {
                Block famStand = MakeBlock("familiarisation_stand", enableDebug ? debug_standingFamiliarizationTime : standingFamiliarizationTime);

                if (famStand != null)
                {
                    famStand.settings.SetValue("exo", true);
                    famStand.settings.SetValue("task", true);            // pelvis control task on
                    famStand.settings.SetValue("startDifficulty", enableDebug ? debug_baselineDifficulty : baselineDifficulty);
                }
            }

            // ────────────────────────────────────────
            // 5.  Baseline WITH exo and task
            // ────────────────────────────────────────
            {
                Block baseExo = MakeBlock("baseline_task", enableDebug ? debug_baselineTrialTime : baselineTrialTime);

                if (baseExo != null)
                {
                    baseExo.settings.SetValue("exo", true);
                    baseExo.settings.SetValue("task", true);
                    baseExo.settings.SetValue("startDifficulty", enableDebug ? debug_baselineDifficulty : baselineDifficulty);
                    baseExo.settings.SetValue("do_questionnaire", true);
                }
            }

            // ────────────────────────────────────────
            // 6.  Condition Familiarization
            // ────────────────────────────────────────
            { // this can be skipped if the baseline condition is selected, but nice to have so that the trialnumbers align across all conditions.
                Block famCond = MakeBlock("familiarisation_training", enableDebug ? debug_conditionFamiliarizationTime : conditionFamiliarizationTime);

                if (famCond != null)
                {
                    famCond.settings.SetValue("exo", true);
                    famCond.settings.SetValue("task", false);

                    // condition-specific flags
                    famCond.settings.SetValue("pert", usePerturbations);
                    famCond.settings.SetValue("viz", useVisualisation);
                }
            }

            // ────────────────────────────────────────
            // 7.  Training blocks (three 10-min blocks) (2 trials)
            // ────────────────────────────────────────
            {
                Block tr = MakeBlock($"training", enableDebug ? debug_trainingTime : trainingTime, enableDebug ? debug_nTrainingTrials : nTrainingTrials);

                if (tr != null)
                {
                    tr.settings.SetValue("exo", true);
                    tr.settings.SetValue("task", true);               // pelvis control task on

                    // condition-specific flags
                    tr.settings.SetValue("pert", usePerturbations);
                    tr.settings.SetValue("viz", useVisualisation);
                    tr.settings.SetValue("do_questionnaire", true);

                    // Add number to phase flag so that logging is easier (especially for questionnaires)
                    foreach (var t in tr.trials)
                        t.settings.SetValue("phase", $"training{t.numberInBlock}");
                }
            }
            // ────────────────────────────────────────
            // 8.  Wash-out / free treadmill walking
            // ────────────────────────────────────────
            {
                Block washout = MakeBlock("washout", enableDebug ? debug_washoutTime : washoutTime);

                if (washout != null)
                {
                    washout.settings.SetValue("exo", false);
                    washout.settings.SetValue("task", false);
                }
            }

            // ────────────────────────────────────────
            // 9.  Retention (short-term) – identical to baseline_exo
            // ────────────────────────────────────────
            {
                Block retention = MakeBlock("retention", enableDebug ? debug_baselineTrialTime : baselineTrialTime);

                if (retention != null)
                {
                    retention.settings.SetValue("exo", true);
                    retention.settings.SetValue("task", true);
                    retention.settings.SetValue("startDifficulty", enableDebug ? debug_baselineDifficulty : baselineDifficulty);
                    retention.settings.SetValue("do_questionnaire", true);
                }
            }

            // ────────────────────────────────────────
            // 10.  Transfer (exo + increase walking speed by 20%)
            // ────────────────────────────────────────
            {
                Block transfer = MakeBlock("transfer", enableDebug ? debug_baselineTrialTime : baselineTrialTime);

                if (transfer != null)
                {
                    transfer.settings.SetValue("exo", true);
                    transfer.settings.SetValue("task", true);
                    transfer.settings.SetValue("do_questionnaire", true);
                    transfer.settings.SetValue("startDifficulty", enableDebug ? debug_baselineDifficulty : baselineDifficulty);
                    transfer.settings.SetValue("speed_factor", 1.2f);    // 120 % of preferred speed
                }
            }
        }



        // Start the next trial
        public void GoToNextTrial()
        {
            if (_session == null)
            {
                Debug.LogError("No session has been set in the TaskManager, not going to next trial.");
                return;
            }

            // If the current trial is null, this means we are at the start of a block, we should start the first trial.
            if (_currentTrial == null)
            {
                _currentBlock = _session.blocks[0];
                _currentTrial = _currentBlock.firstTrial;
            }
            else if (_currentTrial.status == TrialStatus.InProgress)
            {
                Debug.LogError("Please first end current trial before moving to next one.");
                return;
            }
            else
            {
                // Check if there are more trials in the current block
                if (_currentTrial.numberInBlock < _currentBlock.trials.Count)
                {
                    _currentTrial = _currentBlock.GetRelativeTrial(_currentTrial.numberInBlock + 1);
                }
                // If no more trials in current block, start new block if exists
                else if (_currentBlock.number < _session.blocks.Count)
                {
                    _currentBlock = _session.GetBlock(_currentBlock.number + 1);
                    _currentTrial = _currentBlock.firstTrial;
                }
                else
                {
                    Debug.LogError("There are no more trials left in this block, and no more blocks left in the session. Ending Session.");
                    EndSession();
                    return;
                }
            }

            OnTrialChanged();
        }

        // As soon as the previous trial ends, I want the next one to be prepared, even before going to the next trial (visually more informative for user and experimenter)
        public void PrepareNextTrial()
        {
            Trial nextTrial = _session.NextTrial;
            calibrationManager.EnableKneeTrackers(nextTrial.settings.GetBool("exo")); // If we are not using the exo, we don't have the knee trackers, so we set them based on the exo setting.

            bool doTaskNext = nextTrial.settings.GetBool("task");
            taskCanvas.enabled = doTaskNext;

            bool doVisualizationNext = nextTrial.settings.GetBool("viz");
            visualizationManager.SetEnabled(doVisualizationNext);
        }

        // if for any reason, we didn't run preparenexttrial before (skipping around for trials), we still want to prepare the trial accordingly, so we always run this one anyway
        public void PrepareThisTrial() 
        {
            calibrationManager.EnableKneeTrackers(useExo); // If we are not using the exo, we don't have the knee trackers, so we set them based on the exo setting.
            taskCanvas.enabled = doTask;
            visualizationManager.SetEnabled(doVisualization);
        }

        // Start the next trial
        int startCounter = 0;

        public void StartCurrentTrial()
        {
            StartCurrentTrial(false);
        }

        public void StartCurrentTrial(bool forceStart = false)
        {
            // To make sure we dont double start the same trial accidentally
            if (!forceStart)
            {
                if (_currentTrial.status != TrialStatus.NotDone)
                {
                    startCounter++;
                    Debug.LogWarning($"Trial not done yet, not starting current trial (Attempt {startCounter}/3)");

                    if (startCounter >= 3)
                    {
                        Debug.LogWarning($"Force starting trial after {startCounter} attempts - ending current trial first");
                        EndCurrentTrial();
                        // Wait a frame for the trial to properly end, then restart
                        StartCoroutine(ForceRestartTrial());
                        return;
                    }
                    return;
                }
            }
            startCounter = 0; // Reset counter on successful start

            // Reset and initialize time tracking for new trial
            ResetTimeTracking();

            // Get trial duration first
            trialDuration = _currentTrial.settings.GetFloat("duration");
            
            // Handle custom start time if needed
            if (useCustomStartSettingsNextTrial)
            {
                trialStartTimeOffset = customTrialStartTime;
                
                if (trialStartTimeOffset > 0)
                    Debug.Log($"Starting trial with custom start time: {trialStartTimeOffset:F1}s, make sure you also adjust the start score accordingly.");
            }
            else
            {
                trialStartTimeOffset = 0.0f;
            }

            // Begin trial and activate time tracking
            _currentTrial.Begin();
            trialTimeActive = true;

            Debug.Log($"Started trial {_currentTrial.number} (Phase: {_currentTrial.settings.GetString("phase")}, Duration: {trialDuration}s)");

            // Set condition settings
            udpLokomat.doPerturbations = doPerturbations;
            udpLokomat.StartTrial();
            visualizationManager.SetEnabled(doVisualization);
            visualizationManager.SetScaling(); // Update scaling according to the current gain (we divide by the gain so that everyone's visualization is equally visible.

            // and the task settings
            int startDifficulty = _currentTrial.settings.GetInt("startDifficulty");
            string phase = _currentTrial.settings.GetString("phase");

            levelManager.enableLevelAdvancing = (phase == "training1" || phase == "training2"); // we only want to advance levels while training.
            lvlText.enabled = levelManager.enableLevelAdvancing; // we don't need the level indicator if we are not using the levels.

            taskCanvas.enabled = doTask;
            pelvisControl.ResetGame(false, startDifficulty);
            if (doTask)
            {
                pelvisControl.StartGame();

                marbleOnPlate.SetLevelRunTime(trialStartTimeOffset); // this also sets the level accordingly

                if (useCustomStartSettingsNextTrial)
                    pelvisControl.SetScore(customStartScore);
            }

            // save settings for logging
            _currentTrial.result["phase"] = phase;
            _currentTrial.result["task"] = doTask;
            _currentTrial.result["perturbations"] = doPerturbations;
            _currentTrial.result["visualizations"] = doVisualization;
            _currentTrial.result["exo"] = _currentTrial.settings.GetBool("exo");
            _currentTrial.result["startDifficulty"] = startDifficulty;

            // turn this off so that we don't accidentally do it twice.
            useCustomStartSettingsNextTrial = false; 
        }

        private IEnumerator ForceRestartTrial()
        {
            // Wait a frame to ensure the trial has properly ended
            yield return null;
            
            Debug.Log("Force restarting trial after ending previous one");
            StartCurrentTrial(true);
        }

        public void PauseCurrentTrial()
        {
            if (_currentTrial.status == TrialStatus.Done)
            {
                Debug.LogError("Trial no longer running, not pausing.");
                return;
            }

            if (!trialTimeActive)
            {
                Debug.LogWarning("Trial is already paused.");
                return;
            }

            // Store current elapsed time before pausing
            pausedElapsedTime = TotalElapsedTime;
            trialTimeActive = false;

            Debug.Log($"Paused trial {_currentTrial.number} (Phase: {_currentTrial.settings.GetString("phase")}) at {pausedElapsedTime:F1}s");

            udpLokomat.StartTrial(false); // stop the lokomat trial

            if (doTask)
                pelvisControl.PauseGame();

            foreach (var t in _session.trackedObjects)
            {
                if (t != null)
                {
                    t.PauseRecording();
                }
            }
        }

        public void ResumeCurrentTrial()
        {
            if (_currentTrial.status == TrialStatus.Done)
            {
                Debug.LogError("Trial already ended, not resuming.");
                return;
            }

            if (trialTimeActive)
            {
                Debug.LogWarning("Trial is already running.");
                return;
            }

            Debug.Log($"Resumed trial {_currentTrial.number} (Phase: {_currentTrial.settings.GetString("phase")}) at {pausedElapsedTime:F1}s");

            // Restart time tracking from current point - adjust start time to account for already elapsed time
            trialStartTime = Time.fixedTime;
            trialStartTimeOffset = pausedElapsedTime;
            trialTimeActive = true;

            udpLokomat.StartTrial(true); // start the lokomat trial

            if (doTask)
                pelvisControl.ResumeGame();

            foreach (var t in _session.trackedObjects)
            {
                if (t != null)
                {
                    t.ResumeRecording();
                }
            }
        }

        public void EndCurrentTrial()
        {
            if (_currentTrial.status == TrialStatus.Done)
            {
                Debug.LogError("Trial no longer running, not ending.");
                return;
            }

            float finalElapsedTime = TotalElapsedTime;
            Debug.Log($"Ending trial {_currentTrial.number} (Phase: {_currentTrial.settings.GetString("phase")}) after {finalElapsedTime:F1}s");

            _currentTrial.result["move_speed"] = udpLokomat.GetValueByName("treadmillSpeed"); // We do this at the end, since we may want to slowly ramp up the speed at the beginning.
            _currentTrial.result["trial_duration"] = finalElapsedTime; // Log the actual trial duration

            // Stop time tracking
            trialTimeActive = false;

            // Show questionnaire if needed
            if (_currentTrial.settings.GetBool("do_questionnaire"))
                questionnaireManager.ActivateCurrent();
            else
                questionnaireManager.DisableAll();

            // We reset the trial time & stop the lokomat trial after
            udpLokomat.ResetTrial(true);
            udpLokomat.doPerturbations = false;

            pelvisControl.StopGame();
            visualizationManager.SetEnabled(false);

            // ───────── wait for treadmill to stop, then close the trial ───────
            // This way, the data is saved after the treadmill has stopped, so we dont get a big lag spike while walking.
            StartCoroutine(WaitForLokomatStopAndEnd());
        }

        private IEnumerator WaitForLokomatStopAndEnd()
        {
            udpLokomat.SetTreadmillTargetSpeed(0.0f); // zero the target speed

            const float speedThreshold = 1e-4f;           // m/s (effectively zero)
            const float timeout = 10f;             // seconds - just to be sure it doesn't keep going forever

            float t0 = Time.time;
            while (Time.time - t0 < timeout)
            {
                if (udpLokomat.GetValueByName("treadmillSpeed") < speedThreshold)
                    break;                                // treadmill is stopped

                yield return null;                        // wait one frame
            }

            // Safety: only end once
            if (_currentTrial != null && _currentTrial.status != TrialStatus.Done)
                _currentTrial.End();

            // Prepare for the next trial.
            PrepareNextTrial();
        }


        // Go to the previous trial
        public void GoToPreviousTrial()
        {
            if (_session == null)
            {
                Debug.LogWarning("No session has been set in the TaskManager. Not going to previous trial.");
                return;
            }

            if (_currentTrial.status == TrialStatus.InProgress)
            {
                Debug.LogWarning("Please first end current trial before moving to previous one.");
                return;
            }

            if (_currentTrial.numberInBlock <= 1)
            {
                Debug.Log("There is no previous trial in this block. Going to last trial of previous block.");
                if (_currentBlock.number < _session.blocks.Count)
                {
                    _currentBlock = _session.GetBlock(_currentBlock.number - 1);
                    _currentTrial = _currentBlock.lastTrial;
                }
                else
                {
                    Debug.Log("Also no previous block.");
                    return;
                }
            }
            else
            {
                _currentTrial = _currentBlock.GetRelativeTrial(_currentTrial.numberInBlock - 1);
            }

            OnTrialChanged();
        }

        public void LogExtraParticipantDetails()
        {
            _session.participantDetails["height_scale"] = calibrationManager.data.scale;
        }

        public AvatarType GetParticipantGender()
        {
            if (_session == null)
                _session = Session.instance;

            AvatarType defaultGender = AvatarType.Female;

            if (_session == null)
            {
                Debug.LogError("Can't set gender because can't find UXF session");
                return defaultGender;
            }

            if (_session.participantDetails.TryGetValue("gender", out var wObj) && wObj is string gender)
            {
                bool isMale = gender == "Male";
                bool isFemale = gender == "Female";

                if (isMale)         return AvatarType.Male;
                else if (isFemale)  return AvatarType.Female;
                else                return defaultGender;
            }
            else
            {
                //throw new InvalidOperationException("Participant detail 'weight' is missing or not a valid float.");
                Debug.LogError("Can't set weight because can't find (valid) value");
                return defaultGender;
            }
        }

        public void GoToSpecificTrial(int trialNumber)
        {
            if (_session == null)
            {
                Debug.LogError("No session has been set in the TaskManager. Cannot jump to trial.");
                return;
            }

            // Check if current trial is in progress
            if (_currentTrial != null && _currentTrial.status == TrialStatus.InProgress)
            {
                Debug.LogError("Current trial is in progress. Please end the current trial before jumping to another trial.");
                return;
            }

            // Validate trial number
            if (trialNumber < 1 || trialNumber > _session.Trials.Count())
            {
                Debug.LogError($"Invalid trial number: {trialNumber}. Valid range is 1 to {_session.Trials.Count()}");
                return;
            }

            // Get the trial (UXF uses 1-based indexing for trial numbers, but 0-based for arrays)
            Trial targetTrial = _session.GetTrial(trialNumber);
            if (targetTrial == null)
            {
                Debug.LogError($"Could not find trial number {trialNumber}");
                return;
            }

            // Set the current trial and block
            _currentTrial = targetTrial;
            _currentBlock = targetTrial.block;

            OnTrialChanged();
        }


        private void OnTrialChanged()
        {
            if (_currentTrial == null) return;

            // Just to be sure, we set the settings that may have been skipped if we skipped the preparation in the previous trial
            PrepareThisTrial();

            // Update UI
            trialInfoBar.UpdateInfo(_currentTrial);
            currentTrialNr = _currentTrial.number;

            // Trigger event
            OnChangeTrial?.Invoke(_currentTrial.number);

            // Centralized debug logging
            string phaseInfo = _currentTrial.settings.GetString("phase");
            Debug.Log($"Current trial: {_currentTrial.number} (Phase: {phaseInfo})");
        }

        // Helper methods for better time tracking control
        public bool IsTrialActive => _currentTrial != null && _currentTrial.status == TrialStatus.InProgress;
        public bool IsTrialTimeActive => trialTimeActive;
        public float GetTrialDuration => trialDuration;
        public float GetRemainingTime => Mathf.Max(0, trialDuration - TotalElapsedTime);
        
        /// <summary>
        /// Get a formatted time string for UI display
        /// </summary>
        public string GetFormattedElapsedTime() => $"{TotalElapsedTime:F1}s";
        
        /// <summary>
        /// Get a formatted remaining time string for UI display
        /// </summary>
        public string GetFormattedRemainingTime() => $"{GetRemainingTime:F1}s";

#if UNITY_EDITOR
        // Quality-of-life: right-click on the component header -> "Start Game"
        [ContextMenu("Previous Trial")]
        private void PreviousTrialEditor() => GoToPreviousTrial();
        [ContextMenu("End Trial")]
        private void EndTrialEditor() => EndCurrentTrial();
        [ContextMenu("Next Trial")]
        private void NextTrialEditor() => GoToNextTrial();
        [ContextMenu("Start Trial")]
        private void StartTrialEditor() => StartCurrentTrial();
        [ContextMenu("Pause Trial")]
        private void PauseTrialEditor() => PauseCurrentTrial();
        [ContextMenu("Resume Trial")]
        private void ResumeTrial() => ResumeCurrentTrial();
        [ContextMenu("Jump to Selected Trial")]
        private void JumpToTrialEditor() => GoToSpecificTrial(targetTrialNumber);
#endif
    }
}
