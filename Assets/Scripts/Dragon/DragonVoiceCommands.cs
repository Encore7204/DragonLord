using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using UnityEngine.Windows.Speech;
#endif

public class DragonVoiceCommands : MonoBehaviour
{
    [System.Serializable]
    public class VoiceCommand
    {
        public string commandName;
        [Tooltip("Accepted spellings. Add phonetic variants if a word is not recognised.")]
        public string[] phrases;
        public KeyCode fallbackKey;
        public UnityEvent onCommand = new UnityEvent();
    }

    public VoiceCommand[] commands =
    {
        new VoiceCommand
        {
            commandName = "Dracarys",
            phrases = new[] { "dracarys", "drakarys", "dra carries", "drak carries" },
            fallbackKey = KeyCode.F
        },
        new VoiceCommand
        {
            commandName = "Dohaeris",
            phrases = new[] { "dohaeris", "dohaires", "doe hair is", "do hair is" },
            fallbackKey = KeyCode.None
        },
        new VoiceCommand
        {
            commandName = "Soves",
            phrases = new[] { "soves", "so ves", "so vess", "sow ves", "sovez" },
            fallbackKey = KeyCode.None
        },
        new VoiceCommand
        {
            commandName = "Lykiri",
            phrases = new[] { "lykiri", "lykirie", "lee keery", "lick eery" },
            fallbackKey = KeyCode.None
        }
    };

    [Header("Recognition")]
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    public ConfidenceLevel minimumConfidence = ConfidenceLevel.Low;
#endif
    public bool useKeyboardFallback = true;
    public bool logToConsole = true;

    private readonly Dictionary<string, VoiceCommand> phraseToCommand = new Dictionary<string, VoiceCommand>();

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    private KeywordRecognizer recognizer;
#endif

    public static bool VoiceAvailable { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        VoiceAvailable = false;
    }

    public string LastCommand { get; private set; }
    public float LastCommandTime { get; private set; }
    public int VoiceCommandCount { get; private set; }

    private void Start()
    {
        BuildPhraseTable();
        StartRecognizer();
    }

    private void Update()
    {
        if (!useKeyboardFallback)
            return;

        foreach (VoiceCommand command in commands)
        {
            if (command.fallbackKey != KeyCode.None && GameSettings.KeyboardCommandsAllowed && Input.GetKeyDown(command.fallbackKey))
                Execute(command);
        }
    }

    private void OnDestroy()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (recognizer == null)
            return;

        if (recognizer.IsRunning)
            recognizer.Stop();

        recognizer.OnPhraseRecognized -= OnPhraseRecognized;
        recognizer.Dispose();
#endif
    }

    private void BuildPhraseTable()
    {
        foreach (VoiceCommand command in commands)
        {
            if (command.phrases == null)
                continue;

            foreach (string phrase in command.phrases)
            {
                string key = phrase.Trim().ToLowerInvariant();
                if (key.Length > 0 && !phraseToCommand.ContainsKey(key))
                    phraseToCommand.Add(key, command);
            }
        }
    }

    private void StartRecognizer()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (phraseToCommand.Count == 0)
        {
            Debug.LogWarning("DragonVoiceCommands: no phrases configured.");
            return;
        }

        try
        {
            string[] keywords = new string[phraseToCommand.Count];
            phraseToCommand.Keys.CopyTo(keywords, 0);

            recognizer = new KeywordRecognizer(keywords, minimumConfidence);
            recognizer.OnPhraseRecognized += OnPhraseRecognized;
            recognizer.Start();
            VoiceAvailable = true;

            if (logToConsole)
                Debug.Log("DragonVoiceCommands: listening for " + string.Join(", ", keywords));
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("DragonVoiceCommands: speech recognition unavailable, using keyboard only. " + e.Message);
        }
#else
        Debug.LogWarning("DragonVoiceCommands: speech recognition requires Windows, using keyboard only.");
#endif
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    private void OnPhraseRecognized(PhraseRecognizedEventArgs args)
    {
        if (!phraseToCommand.TryGetValue(args.text.ToLowerInvariant(), out VoiceCommand command))
            return;

        VoiceCommandCount++;

        if (logToConsole)
            Debug.Log($"Voice: \"{args.text}\" -> {command.commandName} ({args.confidence}, {args.phraseDuration.TotalSeconds:0.00}s)");

        Execute(command);
    }
#endif

    private void Execute(VoiceCommand command)
    {
        // Ignore commands while the game is paused (pause menu, welcome or end screen).
        if (Time.timeScale == 0f)
            return;

        LastCommand = command.commandName;
        LastCommandTime = Time.time;
        command.onCommand?.Invoke();
    }
}