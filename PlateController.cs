using MLNLab.Tasks;
using UnityEngine;

/// Moves the PlateGenerator object according to pelvisPosition*gain. Should only be used for visualization, nothing else.
/// Call SetPelvisPosition(x) each frame from your mocap / treadmill code.
public class PlateController : MonoBehaviour 
{
    private PelvisControlGameManager pelvisControl;

    [Header("Offset")]
    [SerializeField] private Vector3 posOffset = Vector3.zero;

    [Header("Settings")]
    public float movementGain = 1f;      // unitless

    public bool manualControl = false;
    Vector3 startPos;

    public Vector3 StartPos => startPos;
    public Vector3 RelativePos => transform.position - startPos;

    private void Awake()
    {
        startPos = transform.position;
        if (!pelvisControl) pelvisControl = FindFirstObjectByType<PelvisControlGameManager>();
    }


    void LateUpdate()
    {
        if (manualControl) return; // allows you to move the object using the transform gizmo's in the scene view etc.

        if (pelvisControl == null) return;

        transform.position = startPos + new Vector3(pelvisControl.RelativePelvisPosition * movementGain, 0, 0) + posOffset;
    }
}