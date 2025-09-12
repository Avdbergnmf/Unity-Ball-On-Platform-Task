using MLNLab.Tasks;
using MLNLab.UI;
using UnityEngine;

public class MarbleGameUISetter : MonoBehaviour
{
    [SerializeField] private TMPTextSetter levelSetter;
    [SerializeField] private TMPTextSetter scoreSetter;
    [SerializeField] private TMPTextShowAndFade levelupText;

    private SpawnPointsPopup pointsPopup;
    private PelvisControlGameManager pelvisControl;

    private void Awake()
    {
        pelvisControl ??= FindFirstObjectByType<PelvisControlGameManager>();
        pointsPopup ??= FindFirstObjectByType<SpawnPointsPopup>();

        if (pelvisControl == null )
        {
            Debug.Log("PelvisControl not found! UI Can't be set");
            return;
        }

        pelvisControl.OnChangeLevel.AddListener(levelSetter.SetText);
        pelvisControl.OnChangeScore.AddListener(scoreSetter.SetText);
        pelvisControl.OnAdvanceLevel.AddListener(levelupText.ShowAndFade);

        if (pointsPopup != null)
            pelvisControl.OnPointsAdded.AddListener(pointsPopup.Spawn);
        else Debug.Log("Can't find points popup in scene.");
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
