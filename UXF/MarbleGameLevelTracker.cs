using UnityEngine;
using UXF;

namespace MLNLab.Tasks
{
    public class MarbleGameLevelTracker : Tracker
    {
        private PelvisControlGameManager pelvisControl;
        CircularProfileShape shape;

        // ───────────────────────────── Tracker contract data ──────────────────────────────
        public override string MeasurementDescriptor => "level";

        private static readonly string[] _customHeader =
        {
            "level",
            //"center_width",
            //"center_height",
            "deg"
            //"nrad_cos"
        };
        public override System.Collections.Generic.IEnumerable<string> CustomHeader => _customHeader;

        // cached values written by LogLevel()
        private int _levelValue = 0;
        //private float _centerWidth = 0f;
        //private float _centerHeight = 0f;
        private float _deg = 0f;
        //private float _nradCos = 0f;

        protected override UXFDataRow GetCurrentValues()
        {
            var row = new UXFDataRow
            {
                ("level",        _levelValue),
                //("center_width", _centerWidth),
                //("center_height", _centerHeight),
                ("deg",  _deg)//,
                //("nrad_cos",   _nradCos)
            };
            return row;
        }

        // ──────────────────────────────── Unity lifecycle ─────────────────────────────────
        private void Awake()
        {
            // auto-find refs if not wired in Inspector
            pelvisControl ??= FindFirstObjectByType<PelvisControlGameManager>();
            //shape ??= FindFirstObjectByType<CosineProfileShape>();
            shape ??= (CircularProfileShape)FindFirstObjectByType<ShapeGenerator>().Shape;

            if (pelvisControl == null)
            {
                Debug.LogError($"{nameof(MarbleGameLevelTracker)} – PelvisCenteringTask not found.");
                enabled = false;            // disable the tracker
                return;
            }

            if (shape == null)
            {
                Debug.LogError($"{nameof(CircularProfileShape)} – ProfileShape not found.");
                enabled = false;
                return;
            }

            // manual mode: rows are written only from our callbacks
            updateType = TrackerUpdateType.Manual;

            // subscribe to events
            pelvisControl.OnGameStart.AddListener(OnGameStarted);
            pelvisControl.OnChangeLevel.AddListener(OnLevelChanged);
        }

        // ───────────────────────────── Event callbacks ────────────────────────────────────
        private void OnGameStarted()
        {
            // first level must be logged immediately after the game is started
            if (Recording && pelvisControl.State == PelvisControlGameManager.GameState.Started)
                LogLevel(pelvisControl.Level);
        }

        private void OnLevelChanged(float newLevel)
        {
            if (!Recording) return;
            if (pelvisControl.State != PelvisControlGameManager.GameState.Started) return;

            LogLevel(Mathf.RoundToInt(newLevel));
        }

        // ────────────────────────────────── Helper ─────────────────────────────────────────
        private void LogLevel(int level)
        {
            _levelValue = level;

            // pull shape profile for this level
            if (shape != null)
            {
                //_centerWidth = diff.centerWidth;
                //_rampLength = diff.rampLength;
                //_rampAngle = diff.rampAngle;

                //_centerWidth = shape.W;
                //_centerHeight = shape.H;
                _deg = shape.arcDegrees;
                //_nradCos = shape.n;
            }
            else      // fallback if not initialised
            {
                //_centerWidth = _rampLength = _nradCos = 0f;
                _deg = 0f;
            }

            RecordRow();                       // base class adds the time stamp
        }
    }

}