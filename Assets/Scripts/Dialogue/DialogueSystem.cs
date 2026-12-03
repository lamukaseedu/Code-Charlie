using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class DialogueSystem : MonoBehaviour
{
    [SerializeField] private string playerName = "Charlie";
    [SerializeField] private TMP_Text textBox;
    [SerializeField] private GameObject player;

    [Header("Text Timing")]
    [Tooltip("Seconds between character reveals. Lower values scroll faster; 0 reveals the whole line immediately.")]
    [Min(0f)]
    [SerializeField] private float characterDelay = 0.08f;
    [Tooltip("Seconds the completed line stays visible before advancing. Set to 0 to require the advance input. Dialogue Events can override this.")]
    [Min(0f)]
    [SerializeField] private float lineHoldDuration = 2f;

    public float DefaultAutoAdvanceDelay => Mathf.Max(0f, lineHoldDuration);

    public struct LineVoice
    {
        public AudioSource Source;
        public AudioClip Clip;
    }

    private sealed class DialogueRequest
    {
        public List<List<string>> Lines;
        public List<LineVoice> Voices;
        public System.Action OnCompleted;
        public float AutoAdvanceDelay;
        public bool MovementEnabled;
    }

    private readonly Queue<DialogueRequest> dialogueQueue = new();

    private DialogueRequest currentDialogue;
    private AudioSource activeVoiceSource;
    private bool isPlayingDialogue;

    private WaitForSeconds promptWaitTime = new WaitForSeconds(1f);

    private InputAction advanceDialogueAction;
    private bool enabledAdvanceDialogueAction;
    private int lastAdvanceInputFrame = -1;

    private bool TryConsumeAdvanceInput()
    {
        if (Time.timeScale <= 0f || lastAdvanceInputFrame == Time.frameCount ||
            !advanceDialogueAction.WasPressedThisFrame())
            return false;

        lastAdvanceInputFrame = Time.frameCount;
        return true;
    }

    private void Awake()
    {
        advanceDialogueAction = InputSystem.actions.FindAction(
            "UI/AdvanceDialogue", true
        );
    }

    private void OnEnable()
    {
        enabledAdvanceDialogueAction = !advanceDialogueAction.enabled;
        advanceDialogueAction.Enable();

        StartQueuedDialogue();
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        StopVoice();

        dialogueQueue.Clear();
        currentDialogue = null;

        if (isPlayingDialogue)
        {
            isPlayingDialogue = false;

            if (textBox != null)
                textBox.text = "";

            SetPlayerMovement(true);
        }

        if (enabledAdvanceDialogueAction)
            advanceDialogueAction.Disable();
    }

    // Plays the audio clip assigned to the current dialogue line.
    private void PlayVoice(LineVoice voice)
    {
        StopVoice();

        if (voice.Source == null || voice.Clip == null)
            return;

        activeVoiceSource = voice.Source;
        activeVoiceSource.clip = voice.Clip;
        activeVoiceSource.Play();
    }

    // Stops the currently playing dialogue audio.
    private void StopVoice()
    {
        if (activeVoiceSource != null)
            activeVoiceSource.Stop();

        activeVoiceSource = null;
    }

    IEnumerator ScrollText(string line)
    {
        Debug.Log(line);

        int character = 0;

        while (character < line.Length)
        {
            textBox.text += line[character];
            character++;

            // Check input every frame, including between character reveals.
            float elapsed = 0f;

            while (elapsed < characterDelay)
            {
                if (TryConsumeAdvanceInput())
                {
                    textBox.text += line.Substring(character);

                    // Consume this frame so revealing the text cannot also advance it.
                    yield return null;
                    yield break;
                }

                elapsed += Time.deltaTime;
                yield return null;
            }
        }
    }

    IEnumerator ReadLine(List<string> dialogueLine, float autoAdvanceDelay)
    {
        string speaker = dialogueLine[0];
        string line = dialogueLine[1];

        textBox.text = speaker;

        yield return StartCoroutine(ScrollText(line));

        if (autoAdvanceDelay > 0f)
        {
            float elapsed = 0f;

            while (elapsed < autoAdvanceDelay)
            {
                if (TryConsumeAdvanceInput())
                {
                    break;
                }

                elapsed += Time.deltaTime;
                yield return null;
            }
        }
        else
        {
            yield return promptWaitTime;

            textBox.text +=
                $"   (Press {advanceDialogueAction.GetBindingDisplayString()} to Continue)";

            while (!TryConsumeAdvanceInput())
            {
                yield return null;
            }
        }

        textBox.text = "";
    }

    private void StartQueuedDialogue()
    {
        if (isPlayingDialogue ||
            dialogueQueue.Count == 0 ||
            !isActiveAndEnabled)
        {
            return;
        }

        isPlayingDialogue = true;
        StartCoroutine(ProcessDialogueQueue());
    }

    private IEnumerator ProcessDialogueQueue()
    {
        while (dialogueQueue.Count > 0)
        {
            DialogueRequest request = dialogueQueue.Dequeue();
            currentDialogue = request;

            SetPlayerMovement(request.MovementEnabled);

            for (int i = 0; i < request.Lines.Count; i++)
            {
                // Play the audio associated with this dialogue line.
                if (request.Voices != null && i < request.Voices.Count)
                    PlayVoice(request.Voices[i]);

                yield return ReadLine(
                    request.Lines[i],
                    request.AutoAdvanceDelay
                );

                // Stop the previous speaker before advancing.
                StopVoice();
            }

            currentDialogue = null;
            SetPlayerMovement(true);

            try
            {
                request.OnCompleted?.Invoke();
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception, this);
            }

            if (!isActiveAndEnabled)
                yield break;
        }

        isPlayingDialogue = false;
    }

    // Cancels a specific active or queued dialogue.
    public void StopDialogue(System.Action onCompleted)
    {
        if (onCompleted == null)
            return;

        // Remove matching requests from the queue.
        int queuedCount = dialogueQueue.Count;

        for (int i = 0; i < queuedCount; i++)
        {
            DialogueRequest request = dialogueQueue.Dequeue();

            if (request.OnCompleted != onCompleted)
                dialogueQueue.Enqueue(request);
        }

        // Check whether this dialogue is currently playing.
        if (currentDialogue == null ||
            currentDialogue.OnCompleted != onCompleted)
        {
            return;
        }

        // Stop text scrolling, automatic advancement, and voice audio.
        StopAllCoroutines();
        StopVoice();

        currentDialogue = null;
        isPlayingDialogue = false;

        if (textBox != null)
            textBox.text = "";

        SetPlayerMovement(true);

        // Continue processing any other queued dialogue.
        StartQueuedDialogue();
    }

    // Select this method in a Unity Event and enter the player's dialogue text.
    public void StartPlayerDialogue(string text)
    {
        StartDialogue(new List<List<string>>
        {
            new List<string> { playerName + ": ", text }
        }, null, DefaultAutoAdvanceDelay);
    }

    public void StartDialogue(List<List<string>> script)
    {
        StartDialogue(script, null);
    }

    public void StartDialogue(
        List<List<string>> script,
        System.Action onCompleted)
    {
        StartDialogue(script, onCompleted, DefaultAutoAdvanceDelay);
    }

    public void StartDialogue(
        List<List<string>> script,
        System.Action onCompleted,
        float autoAdvanceDelay)
    {
        StartDialogue(script, onCompleted, autoAdvanceDelay, true);
    }

    public void StartDialogue(
        List<List<string>> script,
        System.Action onCompleted,
        float autoAdvanceDelay,
        bool movementEnabled)
    {
        StartDialogue(
            script,
            onCompleted,
            autoAdvanceDelay,
            movementEnabled,
            null
        );
    }

    public void StartDialogue(
        List<List<string>> script,
        System.Action onCompleted,
        float autoAdvanceDelay,
        bool movementEnabled,
        List<LineVoice> voices)
    {
        if (script == null || script.Count == 0)
        {
            Debug.LogWarning("Cannot queue an empty dialogue script.", this);
            return;
        }

        List<List<string>> lines = new List<List<string>>(script.Count);

        foreach (List<string> line in script)
        {
            if (line == null ||
                line.Count < 2 ||
                line[0] == null ||
                line[1] == null)
            {
                Debug.LogWarning(
                    "Each dialogue line must contain a speaker and text.",
                    this
                );

                return;
            }

            lines.Add(new List<string> { line[0], line[1] });
        }

        dialogueQueue.Enqueue(new DialogueRequest
        {
            Lines = lines,
            Voices = voices != null ? new List<LineVoice>(voices) : null,
            OnCompleted = onCompleted,
            AutoAdvanceDelay = Mathf.Max(0f, autoAdvanceDelay),
            MovementEnabled = movementEnabled
        });

        StartQueuedDialogue();
    }

    public string GetPlayerName()
    {
        return playerName;
    }

    public void SetPlayerMovement(bool state)
    {
        if (player != null &&
            player.TryGetComponent(out PlayerMovement movement))
        {
            movement.SetMovementEnabled(state);
        }
    }
}
