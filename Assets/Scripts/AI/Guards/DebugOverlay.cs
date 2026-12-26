using UnityEngine;

public class DebugOverlay : MonoBehaviour
{
    public static bool ShowAILabels { get; private set; }

    [Tooltip("Toggles the AI state and belief labels above sheep and guards.")]
    public KeyCode toggleKey = KeyCode.F3;
    [Tooltip("Start with the labels visible when playing in the editor.")]
    public bool showLabelsInEditor = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ShowAILabels = false;
    }

    private void Awake()
    {
        // On Easy the labels start visible so new players can see what the guards are thinking.
        ShowAILabels = GameSettings.Difficulty == GameDifficulty.Easy || (Application.isEditor && showLabelsInEditor);

        // Console logging costs time in a release build and nobody can read it there.
        Debug.unityLogger.logEnabled = Application.isEditor || Debug.isDebugBuild;
    }

    private void Update()
    {
        if (Input.GetKeyDown(toggleKey))
            ShowAILabels = !ShowAILabels;
    }
}